use eframe::egui::{self, RichText, Ui};

use crate::theme::Theme;

pub fn section_label(ui: &mut Ui, text: &str) {
    ui.label(
        RichText::new(text)
            .size(11.0)
            .color(Theme::ON_SURFACE_VARIANT),
    );
}

pub fn card_frame() -> egui::Frame {
    egui::Frame::default()
        .fill(Theme::SURFACE_CONTAINER_LOW)
        .corner_radius(16)
        .inner_margin(egui::Margin::same(12))
}

pub fn filled_button(ui: &mut Ui, text: &str) -> egui::Response {
    ui.add(
        egui::Button::new(RichText::new(text).color(Theme::ON_PRIMARY).strong())
            .fill(Theme::PRIMARY)
            .min_size(egui::vec2(0.0, 42.0)),
    )
}

pub fn tonal_button(ui: &mut Ui, text: &str) -> egui::Response {
    ui.add(
        egui::Button::new(RichText::new(text).color(Theme::ON_SECONDARY_CONTAINER))
            .fill(Theme::SECONDARY_CONTAINER)
            .min_size(egui::vec2(0.0, 36.0)),
    )
}

/// MD3-переключатель: пилюля-трек с круглым бегунком.
pub fn switch(ui: &mut Ui, on: &mut bool, label: &str) -> egui::Response {
    ui.horizontal(|ui| {
        let size = egui::vec2(44.0, 24.0);
        let (rect, mut response) = ui.allocate_exact_size(size, egui::Sense::click());
        if response.clicked() {
            *on = !*on;
            response.mark_changed();
        }
        let track = egui::Rect::from_min_size(rect.min, size);
        {
            let painter = ui.painter();
            painter.rect_filled(
                track,
                12,
                if *on { Theme::PRIMARY } else { Theme::SURFACE_CONTAINER_HIGHEST },
            );
            let center_x = if *on { track.right() - 12.0 } else { track.left() + 12.0 };
            painter.circle_filled(
                egui::pos2(center_x, track.center().y),
                9.0,
                if *on { Theme::ON_PRIMARY } else { Theme::ON_SURFACE_VARIANT },
            );
        }
        ui.label(label);
        response
    })
    .inner
}

/// Волновая линия прогресса (анимация через request_repaint).
pub fn wave_progress(ui: &mut Ui, height: f32) {
    let width = ui.available_width();
    let (rect, _) = ui.allocate_exact_size(egui::vec2(width, height), egui::Sense::hover());
    let time = ui.input(|input| input.time) as f32;
    let mid = rect.center().y;
    let amplitude = (height / 2.0 - 1.0).max(1.0);
    let mut points = Vec::new();
    let mut x = 0.0;
    while x <= rect.width() {
        let y = mid + ((x / 14.0) + time * 2.4).sin() * amplitude;
        points.push(egui::pos2(rect.left() + x, y));
        x += 2.0;
    }
    ui.painter()
        .add(egui::Shape::line(points, egui::Stroke::new(2.0_f32, Theme::PRIMARY)));
    ui.ctx().request_repaint();
}

/// Строка списка в стиле MD3 (без иконок).
pub fn list_row(ui: &mut Ui, selected: bool, text: &str) -> egui::Response {
    let width = ui.available_width();
    let (rect, response) = ui.allocate_exact_size(egui::vec2(width, 36.0), egui::Sense::click());
    {
        let painter = ui.painter();
        if selected {
            painter.rect_filled(rect.shrink(2.0), 8, Theme::SECONDARY_CONTAINER);
        } else if response.hovered() {
            painter.rect_filled(rect.shrink(2.0), 8, Theme::SURFACE_CONTAINER_HIGH);
        }
        painter.text(
            egui::pos2(rect.left() + 12.0, rect.center().y),
            egui::Align2::LEFT_CENTER,
            text,
            egui::FontId::proportional(14.0),
            if selected {
                Theme::ON_SECONDARY_CONTAINER
            } else {
                Theme::ON_SURFACE
            },
        );
    }
    response
}
