using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Pa2Click;

public enum AppTheme { System, Light, Dark }

/// <summary>Writes the palette + accent brushes into Application resources (used via DynamicResource).</summary>
public static class ThemeManager
{
    public static AppTheme Mode { get; set; } = AppTheme.System;
    public static Color Accent { get; set; } = (Color)ColorConverter.ConvertFromString(AppSettings.DefaultAccent);

    public static bool IsLight => Mode == AppTheme.Light || (Mode == AppTheme.System && SystemUsesLightTheme());

    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v != 0;
        }
        catch
        {
            return false;
        }
    }

    public static void Apply()
    {
        var r = Application.Current.Resources;
        bool light = IsLight;

        Color neutralBorder;
        if (light)
        {
            Set(r, "BgBrush", "#F6F6F8");
            Set(r, "CardBrush", "#FFFFFF");
            Set(r, "WindowBorderBrush", "#DADAE0");
            Set(r, "InputBrush", "#F6F6F8");
            Set(r, "ControlBrush", "#F3F3F6");
            Set(r, "ControlHoverBrush", "#EAEAEF");
            Set(r, "SegmentHostBrush", "#F1F1F4");
            Set(r, "SegmentSelectedBrush", "#FFFFFF");
            Set(r, "TextBrush", "#17171B");
            Set(r, "MutedBrush", "#5E5E68");
            Set(r, "DimBrush", "#8C8C96");
            Set(r, "DividerBrush", "#ECECF0");
            Set(r, "TrackBrush", "#DCDCE2");
            Set(r, "GreenBrush", "#059669");
            Set(r, "AmberBrush", "#D97706");
            neutralBorder = Parse("#E2E2E8");
        }
        else
        {
            Set(r, "BgBrush", "#0E0E11");
            Set(r, "CardBrush", "#151518");
            Set(r, "WindowBorderBrush", "#222228");
            Set(r, "InputBrush", "#111114");
            Set(r, "ControlBrush", "#1C1C21");
            Set(r, "ControlHoverBrush", "#25252B");
            Set(r, "SegmentHostBrush", "#111114");
            Set(r, "SegmentSelectedBrush", "#232328");
            Set(r, "TextBrush", "#F4F4F6");
            Set(r, "MutedBrush", "#9D9DA6");
            Set(r, "DimBrush", "#6E6E77");
            Set(r, "DividerBrush", "#232328");
            Set(r, "TrackBrush", "#2A2A31");
            Set(r, "GreenBrush", "#34D399");
            Set(r, "AmberBrush", "#FBBF24");
            neutralBorder = Parse("#2A2A31");
        }
        Set(r, "RedBrush", "#EF4444");
        Set(r, "NeutralBorderBrush", neutralBorder);

        // Accent-driven brushes: borders, buttons, logo.
        var a = Accent;
        Set(r, "AccentBrush", a);
        Set(r, "AccentHoverBrush", light ? Mix(a, Colors.Black, 0.10) : Mix(a, Colors.White, 0.12));
        Set(r, "CardBorderBrush", Mix(neutralBorder, a, light ? 0.35 : 0.30));
        Set(r, "AccentTextBrush", AccentForeground(a));
    }

    /// <summary>Readable text colour on top of the accent (dark on light accents like yellow).</summary>
    public static Color AccentForeground(Color accent) => Luminance(accent) > 0.55 ? Parse("#111114") : Colors.White;

    public static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static bool TryParseHex(string text, out Color color)
    {
        color = default;
        var t = text.Trim().TrimStart('#');
        if (t.Length != 6 || !int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out int v)) return false;
        color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static void Set(ResourceDictionary r, string key, string hex) => Set(r, key, Parse(hex));

    private static void Set(ResourceDictionary r, string key, Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        r[key] = b;
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    private static double Luminance(Color c)
    {
        static double Lin(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    // ---- HSV helpers (h in degrees, s/v in 0..1) ----
    public static Color FromHsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = (int)(h / 60) switch
        {
            0 => (c, x, 0.0),
            1 => (x, c, 0.0),
            2 => (0.0, c, x),
            3 => (0.0, x, c),
            4 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    public static (double h, double s, double v) ToHsv(Color col)
    {
        double r = col.R / 255.0, g = col.G / 255.0, b = col.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }
}
