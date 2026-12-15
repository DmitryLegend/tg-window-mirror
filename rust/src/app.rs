use std::time::{Duration, Instant};

use eframe::egui::{self, Color32, RichText};

use crate::platform::{self, AppHotkey, RectI, ThumbnailScene};
use crate::settings::{SceneEntry, Settings};
use crate::theme::Theme;
use crate::ui;

#[derive(Clone, Copy, PartialEq, Eq)]
enum Mode {
    Normal,
    Mirror,
}

#[derive(Clone, Copy)]
struct DragState {
    tile: usize,
    region: RectI,
    dest: RectI,
    start: (i32, i32),
}

pub struct App {
    settings: Settings,
    hwnd: isize,
    windows: Vec<(isize, String)>,
    selected_window: Option<usize>,
    selected_scene: Option<usize>,
    scene: ThumbnailScene,
    mode: Mode,
    hotkeys: platform::Hotkeys,
    status: String,
    glass_applied: bool,
    preview_area: RectI,
    client_area: RectI,
    drag: Option<DragState>,
    last_refresh: Instant,
    last_poll: Instant,
}

impl App {
    pub fn new(cc: &eframe::CreationContext<'_>) -> Self {
        Theme::install_fonts(&cc.egui_ctx);
        Theme::apply(&cc.egui_ctx);
        let hwnd = platform::hwnd_from_creation_context(cc);
        let mut app = Self {
            settings: Settings::load(),
            hwnd,
            windows: Vec::new(),
            selected_window: None,
            selected_scene: None,
            scene: ThumbnailScene::new(),
            mode: Mode::Normal,
            hotkeys: platform::Hotkeys::new(),
            status: String::new(),
            glass_applied: false,
            preview_area: RectI::default(),
            client_area: RectI::default(),
            drag: None,
            last_refresh: Instant::now() - Duration::from_secs(10),
            last_poll: Instant::now(),
        };
        app.scene.set_destination(hwnd);
        app.refresh_windows();
        app.resolve_scene();
        app
    }

    fn refresh_windows(&mut self) {
        let selected_hwnd = self
            .selected_window
            .and_then(|index| self.windows.get(index))
            .map(|(hwnd, _)| *hwnd);
        self.windows = platform::enumerate_windows();
        self.selected_window = selected_hwnd
            .and_then(|hwnd| self.windows.iter().position(|(candidate, _)| *candidate == hwnd));
        if self.selected_window.is_none() && !self.windows.is_empty() {
            self.selected_window = Some(0);
        }
    }

    fn resolve_scene(&mut self) {
        let sources: Vec<(isize, String)> = self
            .settings
            .scene
            .iter()
            .filter(|entry| entry.visible)
            .filter_map(|entry| {
                platform::find_window_by_title(&entry.title).map(|hwnd| (hwnd, entry.title.clone()))
            })
            .collect();
        self.scene.set_sources(&sources);
    }

    fn add_selected_window(&mut self) {
        let Some(index) = self.selected_window else { return };
        let Some((_, title)) = self.windows.get(index) else { return };
        if let Some(position) = self.settings.scene.iter().position(|entry| entry.title == *title) {
            self.selected_scene = Some(position);
            return;
        }
        self.settings.scene.push(SceneEntry { title: title.clone(), visible: true });
        self.selected_scene = Some(self.settings.scene.len() - 1);
        self.resolve_scene();
        self.settings.save();
    }

    fn remove_selected_scene(&mut self) {
        let Some(index) = self.selected_scene else { return };
        if index >= self.settings.scene.len() {
            return;
        }
        self.settings.scene.remove(index);
        self.selected_scene = if self.settings.scene.is_empty() {
            None
        } else {
            Some(index.min(self.settings.scene.len() - 1))
        };
        self.resolve_scene();
        self.settings.save();
    }

    fn move_scene(&mut self, delta: isize) {
        let Some(index) = self.selected_scene else { return };
        let target = index as isize + delta;
        if target < 0 || target as usize >= self.settings.scene.len() {
            return;
        }
        let target = target as usize;
        self.settings.scene.swap(index, target);
        self.selected_scene = Some(target);
        self.resolve_scene();
        self.settings.save();
    }

    fn toggle_scene_visibility(&mut self) {
        let Some(index) = self.selected_scene else { return };
        if let Some(entry) = self.settings.scene.get_mut(index) {
            entry.visible = !entry.visible;
        }
        self.resolve_scene();
        self.settings.save();
    }

    fn save_preset(&mut self, index: usize) {
        while self.settings.presets.len() <= index {
            self.settings.presets.push(Vec::new());
        }
        self.settings.presets[index] = self.settings.scene.iter().map(|entry| entry.title.clone()).collect();
        self.settings.save();
        self.status = format!("F{}: сцена сохранена ({})", index + 1, self.settings.scene.len());
    }

    fn apply_preset(&mut self, index: usize) {
        if index >= self.settings.presets.len() || self.settings.presets[index].is_empty() {
            return;
        }
        self.settings.scene = self.settings.presets[index]
            .iter()
            .map(|title| SceneEntry { title: title.clone(), visible: true })
            .collect();
        self.resolve_scene();
        self.status = format!("F{}: сцена загружена", index + 1);
    }

    fn preset_indices(&self) -> Vec<usize> {
        self.settings
            .presets
            .iter()
            .enumerate()
            .filter(|(_, preset)| !preset.is_empty())
            .map(|(index, _)| index)
            .collect()
    }

    fn enter_mirror(&mut self, ctx: &egui::Context) {
        if self.scene.is_empty() {
            self.status = "Сцена пуста - добавь окна в источниках".to_owned();
            return;
        }
        self.mode = Mode::Mirror;
        ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(true));
        platform::set_topmost(self.hwnd, self.settings.top_most);
        platform::set_click_through(self.hwnd, self.settings.click_through);
        let indices = self.preset_indices();
        self.hotkeys.register_session(&indices, self.settings.click_through);
    }

    fn exit_mirror(&mut self, ctx: &egui::Context) {
        if self.mode == Mode::Normal {
            return;
        }
        self.mode = Mode::Normal;
        ctx.send_viewport_cmd(egui::ViewportCommand::Fullscreen(false));
        platform::set_click_through(self.hwnd, false);
        platform::set_topmost(self.hwnd, false);
        self.hotkeys.unregister_all();
        self.settings.save();
    }

    fn snapshot(&mut self) {
        let dir = std::env::var_os("USERPROFILE")
            .map(std::path::PathBuf::from)
            .unwrap_or_default()
            .join("Pictures")
            .join("TgWindowMirror");
        let _ = std::fs::create_dir_all(&dir);
        let name = format!("mirror_{}.png", chrono::Local::now().format("%Y%m%d_%H%M%S"));
        let path = dir.join(name);
        match platform::save_snapshot(self.client_area, &path) {
            Ok(()) => {
                self.status = format!("снимок: {}", path.display());
                if let Ok(mut clipboard) = arboard::Clipboard::new() {
                    let _ = clipboard.set_text(path.display().to_string());
                }
            }
            Err(error) => self.status = format!("снимок не удался: {error}"),
        }
    }

    fn handle_hotkeys(&mut self, ctx: &egui::Context) {
        for hotkey in self.hotkeys.poll() {
            match hotkey {
                AppHotkey::Close => self.exit_mirror(ctx),
                AppHotkey::Snapshot => self.snapshot(),
                AppHotkey::Preset(index) => self.apply_preset(index),
            }
        }
    }

    fn handle_preset_keys(&mut self, ctx: &egui::Context) {
        let keys = [
            egui::Key::F1, egui::Key::F2, egui::Key::F3, egui::Key::F4, egui::Key::F5,
            egui::Key::F6, egui::Key::F7, egui::Key::F8, egui::Key::F9,
        ];
        for (index, key) in keys.into_iter().enumerate() {
            if ctx.input_mut(|input| input.consume_key(egui::Modifiers::SHIFT, key)) {
                self.save_preset(index);
            } else if ctx.input_mut(|input| input.consume_key(egui::Modifiers::NONE, key)) {
                self.apply_preset(index);
            }
        }
    }

    fn header(&mut self, ui: &mut egui::Ui) {
        let header_rect = ui.max_rect();
        let drag = ui.interact(header_rect, egui::Id::new("header_drag"), egui::Sense::click_and_drag());
        if drag.drag_started() {
            ui.ctx().send_viewport_cmd(egui::ViewportCommand::StartDrag);
        }
        if drag.double_clicked() {
            let maximized = ui.ctx().input(|input| input.viewport().maximized).unwrap_or(false);
            ui.ctx().send_viewport_cmd(egui::ViewportCommand::Maximized(!maximized));
        }

        ui.horizontal(|ui| {
            ui.vertical(|ui| {
                ui.label(RichText::new("Fronzes app").size(20.0).strong());
                ui.label(
                    RichText::new("покажи любое окно в стриме Telegram")
                        .size(11.0)
                        .color(Theme::ON_SURFACE_VARIANT),
                );
            });
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if ui.button(RichText::new("×").size(18.0)).clicked() {
                    ui.ctx().send_viewport_cmd(egui::ViewportCommand::Close);
                }
                if ui.button(RichText::new("▢").size(14.0)).clicked() {
                    let maximized = ui.ctx().input(|input| input.viewport().maximized).unwrap_or(false);
                    ui.ctx().send_viewport_cmd(egui::ViewportCommand::Maximized(!maximized));
                }
            });
        });
    }

    fn sources_panel(&mut self, ui: &mut egui::Ui) {
        egui::ScrollArea::vertical().id_salt("sources_scroll").show(ui, |ui| {
            ui::section_label(ui, "СЦЕНА");

            let mut clicked_scene = None;
            for (index, entry) in self.settings.scene.iter().enumerate() {
                let text = if entry.visible {
                    entry.title.clone()
                } else {
                    format!("{}  (скрыто)", entry.title)
                };
                if ui::list_row(ui, self.selected_scene == Some(index), &text).clicked() {
                    clicked_scene = Some(index);
                }
            }
            if let Some(index) = clicked_scene {
                self.selected_scene = Some(index);
            }
            if self.settings.scene.is_empty() {
                ui.label(
                    RichText::new("пусто - добавь окно из списка ниже")
                        .size(11.0)
                        .color(Theme::ON_SURFACE_VARIANT),
                );
            }

            ui.horizontal(|ui| {
                if ui.button("+").clicked() {
                    self.add_selected_window();
                }
                if ui.button("−").clicked() {
                    self.remove_selected_scene();
                }
                if ui.button("↑").clicked() {
                    self.move_scene(-1);
                }
                if ui.button("↓").clicked() {
                    self.move_scene(1);
                }
                if ui.button("●").clicked() {
                    self.toggle_scene_visibility();
                }
            });

            ui.add_space(8.0);
            ui::section_label(ui, "ОКНА");
            let mut clicked_window = None;
            for (index, (_, title)) in self.windows.iter().enumerate() {
                if ui::list_row(ui, self.selected_window == Some(index), title).clicked() {
                    clicked_window = Some(index);
                }
            }
            if let Some(index) = clicked_window {
                self.selected_window = Some(index);
            }
            if ui.button("Обновить").clicked() {
                self.refresh_windows();
            }

            ui.add_space(8.0);
            let mut top_most = self.settings.top_most;
            if ui::switch(ui, &mut top_most, "Поверх всех окон").changed() {
                self.settings.top_most = top_most;
                self.settings.save();
            }
            let mut click_through = self.settings.click_through;
            if ui::switch(ui, &mut click_through, "Клики сквозные").changed() {
                self.settings.click_through = click_through;
                self.settings.save();
            }
            ui.label(
                RichText::new("F1–F9: пресеты · Shift+F1–F9: сохранить")
                    .size(11.0)
                    .color(Theme::ON_SURFACE_VARIANT),
            );
            if !self.status.is_empty() {
                ui.add_space(4.0);
                ui.label(
                    RichText::new(&self.status)
                        .size(11.0)
                        .color(Theme::PRIMARY),
                );
            }
        });
    }

    fn preview_panel(&mut self, ui: &mut egui::Ui) {
        ui::section_label(ui, "ПРЕВЬЮ");
        let available = ui.available_size();
        let button_height = 50.0;
        let preview_size = egui::vec2(available.x, (available.y - button_height - 10.0).max(60.0));
        let (rect, _) = ui.allocate_exact_size(preview_size, egui::Sense::hover());

        ui.painter().rect_stroke(
            rect,
            12,
            egui::Stroke::new(1.0_f32, Theme::OUTLINE),
            egui::StrokeKind::Inside,
        );
        if self.scene.is_empty() {
            ui.painter().text(
                rect.center(),
                egui::Align2::CENTER_CENTER,
                "Добавь окно в источники",
                egui::FontId::proportional(14.0),
                Theme::ON_SURFACE_VARIANT,
            );
        }

        let ppp = ui.ctx().pixels_per_point();
        self.preview_area = RectI::new(
            (rect.min.x * ppp) as i32,
            (rect.min.y * ppp) as i32,
            (rect.width() * ppp) as i32,
            (rect.height() * ppp) as i32,
        );
        self.scene.set_area(self.preview_area);

        ui.add_space(8.0);
        if ui::filled_button(ui, "Начать зеркало").clicked() {
            self.enter_mirror(ui.ctx());
        }
    }

    fn normal_ui(&mut self, ctx: &egui::Context) {
        self.handle_preset_keys(ctx);
        egui::TopBottomPanel::top("header")
            .frame(egui::Frame::default().inner_margin(egui::Margin::symmetric(16, 10)))
            .show(ctx, |ui| self.header(ui));
        egui::TopBottomPanel::top("wave")
            .frame(egui::Frame::default().inner_margin(egui::Margin::symmetric(16, 2)))
            .show(ctx, |ui| ui::wave_progress(ui, 10.0));
        egui::SidePanel::left("sources")
            .exact_width(300.0)
            .resizable(false)
            .frame(egui::Frame::default().inner_margin(egui::Margin::same(8)))
            .show(ctx, |ui| self.sources_panel(ui));
        egui::CentralPanel::default()
            .frame(egui::Frame::default().inner_margin(egui::Margin::same(8)))
            .show(ctx, |ui| self.preview_panel(ui));
    }

    fn mirror_ui(&mut self, ctx: &egui::Context) {
        if ctx.input(|input| input.key_pressed(egui::Key::Escape)) {
            self.exit_mirror(ctx);
            return;
        }
        egui::CentralPanel::default()
            .frame(egui::Frame::default().fill(Color32::BLACK))
            .show(ctx, |ui| {
                let rect = ui.max_rect();
                let ppp = ui.ctx().pixels_per_point();
                let area = RectI::new(
                    (rect.min.x * ppp) as i32,
                    (rect.min.y * ppp) as i32,
                    (rect.width() * ppp) as i32,
                    (rect.height() * ppp) as i32,
                );
                self.client_area = area;
                self.scene.set_area(area);

                for (title, tile) in self.scene.hidden_tiles() {
                    let tile_rect = egui::Rect::from_min_size(
                        egui::pos2(
                            rect.min.x + tile.x as f32 / ppp,
                            rect.min.y + tile.y as f32 / ppp,
                        ),
                        egui::vec2(tile.w as f32 / ppp, tile.h as f32 / ppp),
                    );
                    ui.painter().text(
                        tile_rect.center(),
                        egui::Align2::CENTER_CENTER,
                        title,
                        egui::FontId::proportional(16.0),
                        Theme::ON_SURFACE_VARIANT,
                    );
                }
                if self.scene.is_empty() {
                    ui.painter().text(
                        rect.center(),
                        egui::Align2::CENTER_CENTER,
                        "Источник закрыт. Esc: выйти",
                        egui::FontId::proportional(18.0),
                        Theme::ON_SURFACE_VARIANT,
                    );
                }

                let response = ui.allocate_rect(rect, egui::Sense::click_and_drag());
                if response.drag_started() {
                    if let Some(position) = response.interact_pointer_pos() {
                        let (x, y) = ((position.x * ppp) as i32, (position.y * ppp) as i32);
                        if let Some(tile) = self.scene.tile_index_at(x, y) {
                            let region = self.scene.region_at(tile);
                            let dest = self.scene.dest_at(tile);
                            self.drag = Some(DragState {
                                tile,
                                region,
                                dest,
                                start: ThumbnailScene::map_to_source(x, y, region, dest),
                            });
                        }
                    }
                }
                if response.dragged() {
                    if let (Some(drag), Some(position)) = (self.drag, response.interact_pointer_pos()) {
                        let (x, y) = ((position.x * ppp) as i32, (position.y * ppp) as i32);
                        let current = ThumbnailScene::map_to_source(x, y, drag.region, drag.dest);
                        let crop = RectI::from_ltrb(
                            drag.start.0.min(current.0),
                            drag.start.1.min(current.1),
                            drag.start.0.max(current.0),
                            drag.start.1.max(current.1),
                        );
                        if crop.w >= 16 && crop.h >= 16 {
                            self.scene.set_crop(drag.tile, crop);
                        }
                    }
                }
                if response.drag_stopped() {
                    self.drag = None;
                }
                if response.double_clicked() {
                    if let Some(position) = response.interact_pointer_pos() {
                        let (x, y) = ((position.x * ppp) as i32, (position.y * ppp) as i32);
                        if let Some(tile) = self.scene.tile_index_at(x, y) {
                            self.scene.reset_crop(tile);
                        }
                    }
                }
            });
    }
}

impl eframe::App for App {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        if !self.glass_applied {
            platform::apply_glass(self.hwnd);
            self.glass_applied = true;
        }

        if self.last_refresh.elapsed() > Duration::from_secs(2) {
            self.last_refresh = Instant::now();
            self.refresh_windows();
        }
        if self.last_poll.elapsed() > Duration::from_millis(500) {
            self.last_poll = Instant::now();
            self.scene.poll();
        }
        self.handle_hotkeys(ctx);

        ctx.request_repaint_after(Duration::from_millis(if self.mode == Mode::Mirror { 250 } else { 1000 }));

        match self.mode {
            Mode::Normal => self.normal_ui(ctx),
            Mode::Mirror => self.mirror_ui(ctx),
        }
    }

    fn clear_color(&self, _visuals: &egui::Visuals) -> [f32; 4] {
        egui::Rgba::TRANSPARENT.to_array()
    }
}
