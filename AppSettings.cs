using System.IO;
using System.Text.Json;

namespace Pa2Click;

public sealed class AppSettings
{
    public const string DefaultAccent = "#EC4899"; // rose

    public int Cps { get; set; } = 50;
    public MouseButtonKind Button { get; set; } = MouseButtonKind.Left;
    public int HotkeyVk { get; set; } = 0x75; // F6
    public bool RobloxOnly { get; set; } = true;

    // Key hold ("Maintien" tab)
    public int HoldKeyVk { get; set; } = 0x45;    // E
    public int HoldHotkeyVk { get; set; } = 0x76; // F7
    public bool HoldRepeat { get; set; } = true;

    public bool Topmost { get; set; }
    public AppTheme Theme { get; set; } = AppTheme.System;
    public string Accent { get; set; } = DefaultAccent;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pa2Click", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // Corrupt file: fall back to defaults.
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
            // Not critical.
        }
    }
}
