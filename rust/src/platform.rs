//! Win32-часть: перечисление окон, DWM-превью, хоткеи, стекло, снапшот экрана.

use windows::core::{s, w};
use windows::Win32::Foundation::{BOOL, FALSE, HWND, LPARAM, TRUE};
use windows::Win32::Graphics::Dwm::{
    DwmQueryThumbnailSourceSize, DwmRegisterThumbnail, DwmUnregisterThumbnail,
    DwmUpdateThumbnailProperties, DWM_THUMBNAIL_PROPERTIES, DWM_TNP_OPACITY,
    DWM_TNP_RECTDESTINATION, DWM_TNP_RECTSOURCE, DWM_TNP_SOURCECLIENTAREAONLY, DWM_TNP_VISIBLE,
};
use windows::Win32::Graphics::Gdi::{
    BitBlt, CreateCompatibleBitmap, CreateCompatibleDC, DeleteDC, DeleteObject, GetDC, GetDIBits,
    ReleaseDC, SelectObject, BITMAPINFO, DIB_RGB_COLORS, HGDIOBJ, SRCCOPY,
};
use windows::Win32::System::LibraryLoader::{GetModuleHandleW, GetProcAddress};
use windows::Win32::UI::WindowsAndMessaging::{
    EnumWindows, GetShellWindow, GetWindowLongPtrW, GetWindowTextLengthW, GetWindowTextW,
    GetWindowThreadProcessId, IsIconic, IsWindow, IsWindowVisible, SetWindowLongPtrW, SetWindowPos,
    GWL_EXSTYLE, HWND_NOTOPMOST, HWND_TOPMOST, SWP_NOACTIVATE, SWP_NOMOVE, SWP_NOSIZE,
    WS_EX_LAYERED, WS_EX_TRANSPARENT,
};

use global_hotkey::hotkey::{Code, HotKey, Modifiers};
use global_hotkey::{GlobalHotKeyEvent, GlobalHotKeyManager, HotKeyState};

fn hwnd(value: isize) -> HWND {
    HWND(value as *mut std::ffi::c_void)
}

/// Прямоугольник в физических пикселях.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct RectI {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
}

impl RectI {
    pub fn new(x: i32, y: i32, w: i32, h: i32) -> Self {
        Self { x, y, w, h }
    }

    pub fn from_ltrb(left: i32, top: i32, right: i32, bottom: i32) -> Self {
        Self { x: left, y: top, w: right - left, h: bottom - top }
    }

    pub fn right(&self) -> i32 {
        self.x + self.w
    }

    pub fn bottom(&self) -> i32 {
        self.y + self.h
    }

    pub fn contains(&self, px: i32, py: i32) -> bool {
        px >= self.x && px < self.right() && py >= self.y && py < self.bottom()
    }

    pub fn intersect(&self, other: &RectI) -> RectI {
        RectI::from_ltrb(
            self.x.max(other.x),
            self.y.max(other.y),
            self.right().min(other.right()),
            self.bottom().min(other.bottom()),
        )
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum AppHotkey {
    Close,
    Snapshot,
    Preset(usize),
}

/// Глобальные горячие клавиши через RegisterHotKey (global-hotkey crate).
pub struct Hotkeys {
    manager: Option<GlobalHotKeyManager>,
    registered: Vec<(HotKey, AppHotkey)>,
}

impl Hotkeys {
    pub fn new() -> Self {
        Self {
            manager: GlobalHotKeyManager::new().ok(),
            registered: Vec::new(),
        }
    }

    fn register(&mut self, hotkey: HotKey, action: AppHotkey) {
        if let Some(manager) = &self.manager {
            if manager.register(hotkey).is_ok() {
                self.registered.push((hotkey, action));
            }
        }
    }

    pub fn register_session(&mut self, preset_indices: &[usize], click_through: bool) {
        self.unregister_all();
        if click_through {
            self.register(
                HotKey::new(Some(Modifiers::CONTROL | Modifiers::ALT), Code::KeyQ),
                AppHotkey::Close,
            );
        }
        self.register(
            HotKey::new(Some(Modifiers::CONTROL | Modifiers::ALT), Code::KeyS),
            AppHotkey::Snapshot,
        );
        let codes = [
            Code::F1, Code::F2, Code::F3, Code::F4, Code::F5, Code::F6, Code::F7, Code::F8, Code::F9,
        ];
        for index in preset_indices {
            if let Some(code) = codes.get(*index) {
                self.register(HotKey::new(None, *code), AppHotkey::Preset(*index));
            }
        }
    }

    pub fn unregister_all(&mut self) {
        if let Some(manager) = &self.manager {
            for (hotkey, _) in self.registered.drain(..) {
                let _ = manager.unregister(hotkey);
            }
        }
    }

    pub fn poll(&self) -> Vec<AppHotkey> {
        let mut actions = Vec::new();
        while let Ok(event) = GlobalHotKeyEvent::receiver().try_recv() {
            if event.state != HotKeyState::Pressed {
                continue;
            }
            if let Some((_, action)) = self.registered.iter().find(|(hotkey, _)| hotkey.id() == event.id) {
                actions.push(*action);
            }
        }
        actions
    }
}

pub fn hwnd_from_creation_context(cc: &eframe::CreationContext<'_>) -> isize {
    use raw_window_handle::HasWindowHandle;
    let Ok(handle) = cc.window_handle() else { return 0 };
    match handle.as_raw() {
        raw_window_handle::RawWindowHandle::Win32(win32) => win32.hwnd.get(),
        _ => 0,
    }
}

pub fn enumerate_windows() -> Vec<(isize, String)> {
    unsafe extern "system" fn callback(hwnd: HWND, lparam: LPARAM) -> BOOL {
        unsafe {
            let list = &mut *(lparam.0 as *mut Vec<(isize, String)>);
            if !IsWindowVisible(hwnd).as_bool() {
                return TRUE;
            }
            let length = GetWindowTextLengthW(hwnd);
            if length <= 0 {
                return TRUE;
            }
            let mut buffer = vec![0u16; (length + 1) as usize];
            let copied = GetWindowTextW(hwnd, &mut buffer);
            if copied <= 0 {
                return TRUE;
            }
            list.push((hwnd.0 as isize, String::from_utf16_lossy(&buffer[..copied as usize])));
            TRUE
        }
    }

    let mut list: Vec<(isize, String)> = Vec::new();
    unsafe {
        let _ = EnumWindows(Some(callback), LPARAM(&mut list as *mut _ as isize));
    }
    let shell = unsafe { GetShellWindow() }.0 as isize;
    let own_pid = std::process::id();
    list.retain(|(handle, _)| {
        if *handle == shell {
            return false;
        }
        let mut pid = 0u32;
        unsafe { GetWindowThreadProcessId(hwnd(*handle), Some(&mut pid)) };
        pid != own_pid
    });
    list
}

pub fn find_window_by_title(title: &str) -> Option<isize> {
    enumerate_windows()
        .into_iter()
        .find(|(_, candidate)| candidate == title)
        .map(|(handle, _)| handle)
}

pub fn is_window(handle: isize) -> bool {
    unsafe { IsWindow(hwnd(handle)).as_bool() }
}

pub fn is_iconic(handle: isize) -> bool {
    unsafe { IsIconic(hwnd(handle)).as_bool() }
}

pub fn set_click_through(handle: isize, enabled: bool) {
    unsafe {
        let window = hwnd(handle);
        let style = GetWindowLongPtrW(window, GWL_EXSTYLE);
        let flags = (WS_EX_LAYERED.0 | WS_EX_TRANSPARENT.0) as isize;
        let updated = if enabled { style | flags } else { style & !flags };
        SetWindowLongPtrW(window, GWL_EXSTYLE, updated);
    }
}

pub fn set_topmost(handle: isize, enabled: bool) {
    unsafe {
        let insert_after = if enabled { HWND_TOPMOST } else { HWND_NOTOPMOST };
        let _ = SetWindowPos(hwnd(handle), insert_after, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}

pub fn apply_glass(handle: isize) {
    #[repr(C)]
    struct AccentPolicy {
        accent_state: i32,
        accent_flags: i32,
        gradient_color: u32,
        animation_id: i32,
    }
    #[repr(C)]
    struct WindowCompositionAttributeData {
        attribute: i32,
        data: *mut std::ffi::c_void,
        size_of_data: usize,
    }
    type SetWindowCompositionAttribute =
        unsafe extern "system" fn(HWND, *mut WindowCompositionAttributeData) -> i32;

    unsafe {
        let Ok(module) = GetModuleHandleW(w!("user32.dll")) else { return };
        let Some(procedure) = GetProcAddress(module, s!("SetWindowCompositionAttribute")) else { return };
        let procedure: SetWindowCompositionAttribute = std::mem::transmute(procedure);
        let mut accent = AccentPolicy {
            accent_state: 4, // ACCENT_ENABLE_ACRYLICBLURBEHIND
            accent_flags: 2,
            gradient_color: 0x99181214, // AABBGGRR: тёмный тинт поверх блюра
            animation_id: 0,
        };
        let mut data = WindowCompositionAttributeData {
            attribute: 19, // WCA_ACCENT_POLICY
            data: &mut accent as *mut _ as *mut std::ffi::c_void,
            size_of_data: std::mem::size_of::<AccentPolicy>(),
        };
        procedure(hwnd(handle), &mut data);
    }
}

pub fn save_snapshot(area: RectI, path: &std::path::Path) -> std::io::Result<()> {
    if area.w <= 0 || area.h <= 0 {
        return Err(std::io::Error::new(std::io::ErrorKind::InvalidInput, "пустая область"));
    }
    unsafe {
        let screen = GetDC(hwnd(0));
        let memory = CreateCompatibleDC(screen);
        let bitmap = CreateCompatibleBitmap(screen, area.w, area.h);
        let old = SelectObject(memory, HGDIOBJ(bitmap.0));
        let _ = BitBlt(memory, 0, 0, area.w, area.h, screen, area.x, area.y, SRCCOPY);

        let mut buffer = vec![0u8; (area.w * area.h * 4) as usize];
        let mut info: BITMAPINFO = std::mem::zeroed();
        info.bmiHeader.biSize = std::mem::size_of_val(&info.bmiHeader) as u32;
        info.bmiHeader.biWidth = area.w;
        info.bmiHeader.biHeight = -area.h; // top-down
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = 0; // BI_RGB

        let lines = GetDIBits(
            memory,
            bitmap,
            0,
            area.h as u32,
            Some(buffer.as_mut_ptr() as *mut _),
            &mut info,
            DIB_RGB_COLORS,
        );

        SelectObject(memory, old);
        let _ = DeleteObject(HGDIOBJ(bitmap.0));
        let _ = DeleteDC(memory);
        ReleaseDC(hwnd(0), screen);

        if lines == 0 {
            return Err(std::io::Error::new(std::io::ErrorKind::Other, "GetDIBits failed"));
        }

        let mut image = image::RgbaImage::new(area.w as u32, area.h as u32);
        for (index, pixel) in buffer.chunks_exact(4).enumerate() {
            let x = index as u32 % area.w as u32;
            let y = index as u32 / area.w as u32;
            image.put_pixel(x, y, image::Rgba([pixel[2], pixel[1], pixel[0], 255]));
        }
        image::save_buffer_with_format(
            path,
            &image.into_raw(),
            area.w as u32,
            area.h as u32,
            image::ColorType::Rgba8,
            image::ImageFormat::Png,
        )
        .map_err(|error| std::io::Error::new(std::io::ErrorKind::Other, error.to_string()))
    }
}

// ─── DWM-превью ───────────────────────────────────────────────────────────────

/// Несколько окон в одном окне назначения: сетка DWM-превью с кропом по каждому источнику.
pub struct ThumbnailScene {
    destination: isize,
    area: RectI,
    items: Vec<Item>,
}

struct Item {
    hwnd: isize,
    title: String,
    thumb: Option<isize>,
    crop: RectI,
    source_size: (i32, i32),
    tile: RectI,
    dest: RectI,
    hidden: bool,
}

impl ThumbnailScene {
    pub fn new() -> Self {
        Self { destination: 0, area: RectI::default(), items: Vec::new() }
    }

    pub fn set_destination(&mut self, handle: isize) {
        self.destination = handle;
    }

    pub fn set_area(&mut self, area: RectI) {
        if self.area == area {
            return;
        }
        self.area = area;
        self.layout();
    }

    pub fn is_empty(&self) -> bool {
        self.items.is_empty()
    }

    pub fn set_sources(&mut self, sources: &[(isize, String)]) {
        let mut index = self.items.len();
        while index > 0 {
            index -= 1;
            if !sources.iter().any(|(handle, _)| *handle == self.items[index].hwnd) {
                self.remove_item(index);
            }
        }
        let mut ordered = Vec::with_capacity(sources.len());
        for (handle, title) in sources {
            let mut item = match self.items.iter().position(|candidate| candidate.hwnd == *handle) {
                Some(position) => self.items.remove(position),
                None => Item {
                    hwnd: *handle,
                    title: String::new(),
                    thumb: None,
                    crop: RectI::default(),
                    source_size: (0, 0),
                    tile: RectI::default(),
                    dest: RectI::default(),
                    hidden: false,
                },
            };
            item.title = title.clone();
            ordered.push(item);
        }
        self.items = ordered;
        self.layout();
    }

    fn remove_item(&mut self, index: usize) {
        let item = self.items.remove(index);
        if let Some(thumb) = item.thumb {
            unsafe {
                let _ = DwmUnregisterThumbnail(thumb);
            }
        }
    }

    fn layout(&mut self) {
        if self.destination == 0 {
            return;
        }
        let tiles = grid(self.items.len(), self.area);
        for (index, item) in self.items.iter_mut().enumerate() {
            if item.thumb.is_none() {
                match unsafe { DwmRegisterThumbnail(hwnd(self.destination), hwnd(item.hwnd)) } {
                    Ok(thumb) => item.thumb = Some(thumb),
                    Err(_) => continue,
                }
            }
            let thumb = item.thumb.unwrap();
            let Ok(size) = (unsafe { DwmQueryThumbnailSourceSize(thumb) }) else { continue };
            if size.cx <= 0 || size.cy <= 0 {
                continue;
            }
            item.source_size = (size.cx, size.cy);
            item.tile = tiles[index];
            let full = RectI::new(0, 0, size.cx, size.cy);
            let mut region = if item.crop.w == 0 { full } else { item.crop.intersect(&full) };
            if region.w < 8 || region.h < 8 {
                region = full;
                item.crop = RectI::default();
            }
            item.dest = fit_letterbox(region.w, region.h, item.tile);

            let properties = DWM_THUMBNAIL_PROPERTIES {
                dwFlags: DWM_TNP_RECTDESTINATION
                    | DWM_TNP_RECTSOURCE
                    | DWM_TNP_VISIBLE
                    | DWM_TNP_SOURCECLIENTAREAONLY
                    | DWM_TNP_OPACITY,
                rcDestination: rect(&item.dest),
                rcSource: rect(&region),
                opacity: 255,
                fVisible: if item.hidden { FALSE } else { TRUE },
                fSourceClientAreaOnly: TRUE,
            };
            unsafe {
                let _ = DwmUpdateThumbnailProperties(thumb, &properties);
            }
        }
    }

    /// Проверяет закрытые/свёрнутые окна. true - что-то изменилось.
    pub fn poll(&mut self) -> bool {
        let mut changed = false;
        let mut index = self.items.len();
        while index > 0 {
            index -= 1;
            let handle = self.items[index].hwnd;
            if !is_window(handle) {
                self.remove_item(index);
                changed = true;
                continue;
            }
            let minimized = is_iconic(handle);
            if self.items[index].hidden != minimized {
                self.items[index].hidden = minimized;
                changed = true;
            }
        }
        if changed {
            self.layout();
        }
        changed
    }

    pub fn tile_index_at(&self, x: i32, y: i32) -> Option<usize> {
        self.items.iter().position(|item| item.tile.contains(x, y))
    }

    pub fn dest_at(&self, index: usize) -> RectI {
        self.items.get(index).map(|item| item.dest).unwrap_or_default()
    }

    pub fn region_at(&self, index: usize) -> RectI {
        self.items
            .get(index)
            .map(|item| {
                let full = RectI::new(0, 0, item.source_size.0, item.source_size.1);
                if item.crop.w == 0 { full } else { item.crop.intersect(&full) }
            })
            .unwrap_or_default()
    }

    pub fn set_crop(&mut self, index: usize, crop: RectI) {
        if let Some(item) = self.items.get_mut(index) {
            item.crop = crop;
        }
        self.layout();
    }

    pub fn reset_crop(&mut self, index: usize) {
        if let Some(item) = self.items.get_mut(index) {
            item.crop = RectI::default();
        }
        self.layout();
    }

    /// Скрытые (свёрнутые) тайлы: title + прямоугольник для текста-заглушки.
    pub fn hidden_tiles(&self) -> Vec<(String, RectI)> {
        self.items
            .iter()
            .filter(|item| item.hidden)
            .map(|item| (item.title.clone(), item.tile))
            .collect()
    }

    pub fn map_to_source(x: i32, y: i32, region: RectI, dest: RectI) -> (i32, i32) {
        if dest.w <= 0 || region.w <= 0 {
            return (0, 0);
        }
        let scale = dest.w as f64 / region.w as f64;
        (
            region.x + ((x - dest.x) as f64 / scale) as i32,
            region.y + ((y - dest.y) as f64 / scale) as i32,
        )
    }
}

impl Drop for ThumbnailScene {
    fn drop(&mut self) {
        while !self.items.is_empty() {
            self.remove_item(self.items.len() - 1);
        }
    }
}

fn rect(area: &RectI) -> windows::Win32::Foundation::RECT {
    windows::Win32::Foundation::RECT {
        left: area.x,
        top: area.y,
        right: area.right(),
        bottom: area.bottom(),
    }
}

fn fit_letterbox(source_w: i32, source_h: i32, target: RectI) -> RectI {
    if source_w <= 0 || source_h <= 0 {
        return target;
    }
    let scale = (target.w as f64 / source_w as f64).min(target.h as f64 / source_h as f64);
    let width = ((source_w as f64 * scale) as i32).max(1);
    let height = ((source_h as f64 * scale) as i32).max(1);
    RectI::new(target.x + (target.w - width) / 2, target.y + (target.h - height) / 2, width, height)
}

fn grid(count: usize, bounds: RectI) -> Vec<RectI> {
    if count == 0 {
        return Vec::new();
    }
    let columns = if count == 1 {
        1
    } else {
        (count as f64).sqrt().ceil() as usize
    };
    let rows = count.div_ceil(columns);
    let cell_width = (bounds.w / columns as i32).max(1);
    let cell_height = (bounds.h / rows as i32).max(1);
    let gap = 4;
    (0..count)
        .map(|index| {
            let column = (index % columns) as i32;
            let row = (index / columns) as i32;
            RectI::new(
                bounds.x + column * cell_width + gap,
                bounds.y + row * cell_height + gap,
                (cell_width - gap * 2).max(1),
                (cell_height - gap * 2).max(1),
            )
        })
        .collect()
}
