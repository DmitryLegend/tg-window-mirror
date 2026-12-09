using System.Text.Json;

namespace TgWindowMirror;

sealed class AppSettings
{
    public bool TopMost { get; set; } = true;
    public bool ClickThrough { get; set; }
    public bool ChatInMirror { get; set; } = true;
    public string ChatUrl { get; set; } = "";
    public string LastWindowTitle { get; set; } = "";
    public List<SceneEntry> Scene { get; set; } = new();
    public List<List<string>> Presets { get; set; } = new();
    public Rectangle? ChatOverlayBounds { get; set; }

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TgWindowMirror", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // битый файл настроек - начинаем с дефолтов
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // настройки - не повод падать
        }
    }
}

sealed class SceneEntry
{
    public string Title { get; set; } = "";
    public bool Visible { get; set; } = true;

    public override string ToString() => Visible ? Title : Title + "  (скрыто)";
}
