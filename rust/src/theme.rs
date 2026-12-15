use eframe::egui::{self, Color32, FontFamily, FontId, TextStyle};

pub struct Theme;

impl Theme {
    pub const SURFACE: Color32 = Color32::from_rgb(0x14, 0x12, 0x18);
    pub const SURFACE_CONTAINER_LOW: Color32 = Color32::from_rgb(0x1D, 0x1B, 0x20);
    pub const SURFACE_CONTAINER: Color32 = Color32::from_rgb(0x21, 0x1F, 0x26);
    pub const SURFACE_CONTAINER_HIGH: Color32 = Color32::from_rgb(0x2B, 0x29, 0x30);
    pub const SURFACE_CONTAINER_HIGHEST: Color32 = Color32::from_rgb(0x36, 0x34, 0x3B);
    pub const PRIMARY: Color32 = Color32::from_rgb(0xD0, 0xBC, 0xFF);
    pub const ON_PRIMARY: Color32 = Color32::from_rgb(0x38, 0x1E, 0x72);
    pub const SECONDARY_CONTAINER: Color32 = Color32::from_rgb(0x4A, 0x44, 0x58);
    pub const ON_SECONDARY_CONTAINER: Color32 = Color32::from_rgb(0xE8, 0xDE, 0xF8);
    pub const OUTLINE: Color32 = Color32::from_rgb(0x93, 0x8F, 0x99);
    pub const ON_SURFACE: Color32 = Color32::from_rgb(0xE6, 0xE0, 0xE9);
    pub const ON_SURFACE_VARIANT: Color32 = Color32::from_rgb(0xCA, 0xC4, 0xD0);

    pub fn install_fonts(ctx: &egui::Context) {
        let mut fonts = egui::FontDefinitions::default();
        // Segoe UI с кириллицей (egui-шрифты по умолчанию кириллицу не покрывают)
        if let Ok(bytes) = std::fs::read(r"C:\Windows\Fonts\segoeui.ttf") {
            fonts
                .font_data
                .insert("segoe".to_owned(), egui::FontData::from_owned(bytes).into());
            fonts
                .families
                .entry(FontFamily::Proportional)
                .or_default()
                .insert(0, "segoe".to_owned());
        }
        ctx.set_fonts(fonts);
    }

    pub fn apply(ctx: &egui::Context) {
        let mut visuals = egui::Visuals::dark();
        visuals.panel_fill = Color32::TRANSPARENT;
        visuals.window_fill = Color32::TRANSPARENT;
        visuals.extreme_bg_color = Self::SURFACE_CONTAINER_HIGH;
        visuals.override_text_color = Some(Self::ON_SURFACE);
        visuals.widgets.noninteractive.fg_stroke = egui::Stroke::new(1.0_f32, Self::ON_SURFACE_VARIANT);
        visuals.selection.bg_fill = Self::SECONDARY_CONTAINER;
        visuals.selection.stroke = egui::Stroke::new(1.0_f32, Self::ON_SECONDARY_CONTAINER);
        ctx.set_visuals(visuals);

        let mut style = (*ctx.style()).clone();
        style.text_styles = [
            (TextStyle::Heading, FontId::new(20.0, FontFamily::Proportional)),
            (TextStyle::Body, FontId::new(14.0, FontFamily::Proportional)),
            (TextStyle::Button, FontId::new(14.0, FontFamily::Proportional)),
            (TextStyle::Small, FontId::new(11.0, FontFamily::Proportional)),
            (TextStyle::Monospace, FontId::new(13.0, FontFamily::Monospace)),
        ]
        .into();
        style.spacing.item_spacing = egui::vec2(8.0, 8.0);
        style.spacing.button_padding = egui::vec2(16.0, 8.0);
        ctx.set_style(style);
    }
}
