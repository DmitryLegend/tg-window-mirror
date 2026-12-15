#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod app;
mod platform;
mod settings;
mod theme;
mod ui;

use eframe::egui;

fn main() -> eframe::Result {
    let options = eframe::NativeOptions {
        viewport: egui::ViewportBuilder::default()
            .with_title("Fronzes app")
            .with_inner_size([1240.0, 720.0])
            .with_min_inner_size([1000.0, 600.0])
            .with_decorations(false)
            .with_transparent(true),
        ..Default::default()
    };
    eframe::run_native(
        "Fronzes app",
        options,
        Box::new(|cc| Ok(Box::new(app::App::new(cc)))),
    )
}
