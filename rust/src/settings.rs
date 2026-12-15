use serde::{Deserialize, Serialize};
use std::path::PathBuf;

#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct SceneEntry {
    pub title: String,
    #[serde(default = "default_true")]
    pub visible: bool,
}

fn default_true() -> bool {
    true
}

#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct Settings {
    #[serde(default = "default_true")]
    pub top_most: bool,
    #[serde(default)]
    pub click_through: bool,
    #[serde(default)]
    pub last_window_title: String,
    #[serde(default)]
    pub scene: Vec<SceneEntry>,
    #[serde(default)]
    pub presets: Vec<Vec<String>>,
}

impl Default for Settings {
    fn default() -> Self {
        Self {
            top_most: true,
            click_through: false,
            last_window_title: String::new(),
            scene: Vec::new(),
            presets: vec![Vec::new(); 9],
        }
    }
}

impl Settings {
    pub fn path() -> PathBuf {
        let base = std::env::var_os("APPDATA")
            .map(PathBuf::from)
            .or_else(|| std::env::var_os("HOME").map(PathBuf::from))
            .unwrap_or_else(|| PathBuf::from("."));
        base.join("Fronzes").join("settings.json")
    }

    pub fn load() -> Self {
        let mut settings: Settings = std::fs::read_to_string(Self::path())
            .ok()
            .and_then(|text| serde_json::from_str(&text).ok())
            .unwrap_or_default();
        while settings.presets.len() < 9 {
            settings.presets.push(Vec::new());
        }
        settings
    }

    pub fn save(&self) {
        let path = Self::path();
        if let Some(dir) = path.parent() {
            let _ = std::fs::create_dir_all(dir);
        }
        if let Ok(text) = serde_json::to_string_pretty(self) {
            let _ = std::fs::write(path, text);
        }
    }
}
