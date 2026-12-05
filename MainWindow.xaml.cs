using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Pa2Click;

public partial class MainWindow : Window
{
    private const double WheelSize = 168;

    private readonly ClickEngine _engine = new();
    private readonly KeyHolder _holder = new(SystemParameters.KeyboardDelay, SystemParameters.KeyboardSpeed);
    private readonly HotkeyWatcher _hotkeys = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _saveTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Queue<(double t, long total)> _samples = new();

    private bool _ready;
    private bool _syncingCps;
    private bool _syncingColor;
    private enum CaptureTarget { None, ClickerHotkey, HoldHotkey, HoldKey }
    private CaptureTarget _capture;
    private bool _capturing => _capture != CaptureTarget.None;
    private string _lastStatusKey = "";
    private string _lastHoldStatusKey = "";

    // Current accent in HSV (kept separately so hue survives a 0 brightness / 0 saturation).
    private double _h, _s, _v;

    public MainWindow()
    {
        InitializeComponent();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _settings.Save(); };

        WheelImage.Source = BuildWheelBitmap();
        ApplySettings();
        _ready = true;

        _hotkeys.KeyPressed += OnHotkeyPressed;
        _hotkeys.KeyCaptured += OnHotkeyCaptured;
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;

        _uiTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
        _uiTimer.Tick += (_, _) => RefreshLive();
        _uiTimer.Start();
        RefreshLive();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        _engine.OwnWindow = hwnd;
        _holder.OwnWindow = hwnd;
    }

    private void ScheduleSave()
    {
        if (!_ready) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ================================================================== settings

    private void ApplySettings()
    {
        TabClicker.IsChecked = true;

        SetCps(_settings.Cps);

        switch (_settings.Button)
        {
            case MouseButtonKind.Right: BtnRight.IsChecked = true; break;
            case MouseButtonKind.Middle: BtnMiddle.IsChecked = true; break;
            default: BtnLeft.IsChecked = true; break;
        }

        SetHotkey(_settings.HotkeyVk);
        SetHoldHotkey(_settings.HoldHotkeyVk);
        SetHoldKey(_settings.HoldKeyVk);
        RepeatSwitch.IsChecked = _settings.HoldRepeat;
        _holder.Repeat = _settings.HoldRepeat;

        RobloxSwitch.IsChecked = _settings.RobloxOnly;
        _engine.RobloxOnly = _settings.RobloxOnly;
        _holder.RobloxOnly = _settings.RobloxOnly;
        TopmostSwitch.IsChecked = _settings.Topmost;
        Topmost = _settings.Topmost;

        switch (_settings.Theme)
        {
            case AppTheme.Light: ThemeLight.IsChecked = true; break;
            case AppTheme.Dark: ThemeDark.IsChecked = true; break;
            default: ThemeSystem.IsChecked = true; break;
        }
        ThemeManager.Mode = _settings.Theme;

        if (!ThemeManager.TryParseHex(_settings.Accent, out var accent))
            accent = ThemeManager.Parse(AppSettings.DefaultAccent);
        SetAccent(accent);

        if (_settings.WindowLeft is double l && _settings.WindowTop is double t &&
            l >= SystemParameters.VirtualScreenLeft - 50 && t >= SystemParameters.VirtualScreenTop - 20 &&
            l < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
            t < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l;
            Top = t;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _engine.SetActive(false);
        _holder.SetActive(false);
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _saveTimer.Stop();
        _settings.Save();
        _uiTimer.Stop();
        _hotkeys.Dispose();
        _engine.Dispose();
        _holder.Dispose(); // releases the held key if any
        base.OnClosing(e);
    }

    // ================================================================== tabs & title bar

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (ClickerPage is null || HoldPage is null || SettingsPage is null) return;
        // Hidden (not Collapsed) keeps every page measured, so the window never changes size.
        ClickerPage.Visibility = sender == TabClicker ? Visibility.Visible : Visibility.Hidden;
        HoldPage.Visibility = sender == TabHold ? Visibility.Visible : Visibility.Hidden;
        SettingsPage.Visibility = sender == TabSettings ? Visibility.Visible : Visibility.Hidden;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    // ================================================================== speed

    private void SetCps(int cps)
    {
        cps = Math.Clamp(cps, 1, ClickEngine.MaxCps);
        _engine.Cps = cps;
        _settings.Cps = cps;

        _syncingCps = true;
        CpsSlider.Value = cps;
        CpsBox.Text = cps.ToString();
        _syncingCps = false;

        IntervalText.Text = $"Un clic toutes les {1000.0 / cps:0.#} ms.";
        ScheduleSave();
    }

    private void CpsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingCps || !_ready) return;
        SetCps((int)Math.Round(e.NewValue));
    }

    private void CommitCpsBox()
    {
        if (int.TryParse(CpsBox.Text.Trim(), out int v)) SetCps(v);
        else SetCps(_settings.Cps);
    }

    private void CpsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CommitCpsBox(); ClearFocus(); }
    }

    private void CpsBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitCpsBox();

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int v)) SetCps(v);
    }

    private void ClearFocus()
    {
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, this);
    }

    // ================================================================== click options

    private void MouseButton_Checked(object sender, RoutedEventArgs e)
    {
        var kind = sender == BtnRight ? MouseButtonKind.Right
                 : sender == BtnMiddle ? MouseButtonKind.Middle
                 : MouseButtonKind.Left;
        _engine.Button = kind;
        _settings.Button = kind;
        ScheduleSave();
    }

    private void RobloxSwitch_Changed(object sender, RoutedEventArgs e)
    {
        bool on = RobloxSwitch.IsChecked == true;
        _engine.RobloxOnly = on;
        _holder.RobloxOnly = on;
        _settings.RobloxOnly = on;
        _lastStatusKey = _lastHoldStatusKey = "";
        ScheduleSave();
    }

    private void TopmostSwitch_Changed(object sender, RoutedEventArgs e)
    {
        bool on = TopmostSwitch.IsChecked == true;
        Topmost = on;
        _settings.Topmost = on;
        ScheduleSave();
    }

    // ================================================================== hotkey

    private void UpdateWatchedHotkeys() => _hotkeys.SetWatched(_settings.HotkeyVk, _settings.HoldHotkeyVk);

    private void SetHotkey(int vk)
    {
        _settings.HotkeyVk = vk;
        string name = KeyName(vk);
        HotkeyText.Text = name;
        StartKeyText.Text = name;
        HotkeyHint.Text = "Modifier";
        UpdateWatchedHotkeys();
        _lastStatusKey = "";
        ScheduleSave();
    }

    private void SetHoldHotkey(int vk)
    {
        _settings.HoldHotkeyVk = vk;
        string name = KeyName(vk);
        HoldHotkeyText.Text = name;
        HoldStartKeyText.Text = name;
        HoldHotkeyHint.Text = "Modifier";
        UpdateWatchedHotkeys();
        _lastHoldStatusKey = "";
        ScheduleSave();
    }

    private void SetHoldKey(int vk)
    {
        _settings.HoldKeyVk = vk;
        _holder.Vk = vk;
        string name = KeyName(vk);
        HoldKeyText.Text = name;
        HoldKeyBigText.Text = name;
        HoldKeyHint.Text = "Modifier";
        _lastHoldStatusKey = "";
        ScheduleSave();
    }

    private void HotkeyButton_Click(object sender, RoutedEventArgs e) => BeginCapture(CaptureTarget.ClickerHotkey, HotkeyText, HotkeyHint);
    private void HoldHotkeyButton_Click(object sender, RoutedEventArgs e) => BeginCapture(CaptureTarget.HoldHotkey, HoldHotkeyText, HoldHotkeyHint);
    private void HoldKeyButton_Click(object sender, RoutedEventArgs e) => BeginCapture(CaptureTarget.HoldKey, HoldKeyText, HoldKeyHint);

    private void BeginCapture(CaptureTarget target, TextBlock keyText, TextBlock hint)
    {
        if (_capturing) return;
        _capture = target;
        _engine.SetActive(false);
        _holder.SetActive(false);
        keyText.Text = "…";
        hint.Text = "Appuie sur une touche";
        _hotkeys.BeginCapture(keyboardOnly: target == CaptureTarget.HoldKey);
        RefreshLive();
    }

    private void OnHotkeyCaptured(int vk)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var target = _capture;
            _capture = CaptureTarget.None;

            // The held key can never also be a hotkey: its injected presses would trigger it.
            switch (target)
            {
                case CaptureTarget.ClickerHotkey:
                    if (vk > 0 && vk == _settings.HoldKeyVk) { SetHotkey(_settings.HotkeyVk); Flash(HotkeyHint, "C'est la touche maintenue"); }
                    else SetHotkey(vk > 0 ? vk : _settings.HotkeyVk);
                    break;
                case CaptureTarget.HoldHotkey:
                    if (vk > 0 && vk == _settings.HoldKeyVk) { SetHoldHotkey(_settings.HoldHotkeyVk); Flash(HoldHotkeyHint, "C'est la touche maintenue"); }
                    else SetHoldHotkey(vk > 0 ? vk : _settings.HoldHotkeyVk);
                    break;
                case CaptureTarget.HoldKey:
                    if (vk > 0 && (vk == _settings.HotkeyVk || vk == _settings.HoldHotkeyVk)) { SetHoldKey(_settings.HoldKeyVk); Flash(HoldKeyHint, "Déjà un raccourci"); }
                    else SetHoldKey(vk > 0 ? vk : _settings.HoldKeyVk);
                    break;
            }

            _lastStatusKey = _lastHoldStatusKey = "";
            RefreshLive();
        });
    }

    /// <summary>Shows a short message in place of "Modifier" for 2 seconds.</summary>
    private void Flash(TextBlock hint, string message)
    {
        hint.Text = message;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!_capturing) hint.Text = "Modifier";
        };
        timer.Start();
    }

    // Hotkey thread: one press starts, next press stops. When both features share the
    // same key, they start and stop together.
    private void OnHotkeyPressed(int vk)
    {
        bool clicker = vk == _settings.HotkeyVk;
        bool hold = vk == _settings.HoldHotkeyVk;

        if (clicker && hold)
        {
            bool start = !(_engine.IsActive || _holder.IsActive);
            _engine.SetActive(start);
            _holder.SetActive(start);
        }
        else if (clicker)
        {
            _engine.SetActive(!_engine.IsActive);
        }
        else if (hold)
        {
            _holder.SetActive(!_holder.IsActive);
        }
    }

    private static string KeyName(int vk) => vk switch
    {
        0x05 => "Souris 4",
        0x06 => "Souris 5",
        0x10 => "Shift",
        0x11 => "Ctrl",
        0x12 => "Alt",
        0x14 => "Verr.Maj",
        0x20 => "Espace",
        _ => KeyInterop.KeyFromVirtualKey(vk) switch
        {
            Key.None => $"0x{vk:X2}",
            >= Key.D0 and <= Key.D9 and var k => ((int)(k - Key.D0)).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 and var k => "Num " + (int)(k - Key.NumPad0),
            var k => k.ToString(),
        },
    };

    // ================================================================== main button

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_capturing) return;
        _engine.SetActive(!_engine.IsActive);
        RefreshLive();
    }

    private void HoldStartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_capturing) return;
        _holder.SetActive(!_holder.IsActive);
        RefreshLive();
    }

    private void RepeatSwitch_Changed(object sender, RoutedEventArgs e)
    {
        bool on = RepeatSwitch.IsChecked == true;
        _holder.Repeat = on;
        _settings.HoldRepeat = on;
        ScheduleSave();
    }

    // ================================================================== theme

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        var mode = sender == ThemeLight ? AppTheme.Light
                 : sender == ThemeDark ? AppTheme.Dark
                 : AppTheme.System;
        _settings.Theme = mode;
        ThemeManager.Mode = mode;
        if (_ready) ThemeManager.Apply();
        ScheduleSave();
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Dispatcher.BeginInvoke(() => { if (ThemeManager.Mode == AppTheme.System) ThemeManager.Apply(); });
    }

    // ================================================================== accent colour

    private void SetAccent(Color c, bool keepHsv = false, bool fromHex = false)
    {
        if (!keepHsv)
        {
            var (h, s, v) = ThemeManager.ToHsv(c);
            if (s > 0.001 && v > 0.001) _h = h; // keep previous hue for greys/black
            if (v > 0.001) _s = s;
            _v = v;
        }

        ThemeManager.Accent = c;
        ThemeManager.Apply();
        _settings.Accent = ThemeManager.ToHex(c);
        Icon = RenderLogo(64, c, ThemeManager.AccentForeground(c)); // taskbar icon follows the colour

        _syncingColor = true;
        if (!fromHex) HexBox.Text = ThemeManager.ToHex(c);
        BrightnessSlider.Value = _v;
        BrightnessSlider.Background = new LinearGradientBrush(Colors.Black, ThemeManager.FromHsv(_h, _s, 1), 0);
        _syncingColor = false;

        double r = WheelSize / 2;
        double rad = _h * Math.PI / 180;
        Canvas.SetLeft(WheelSelector, r + Math.Cos(rad) * _s * r - WheelSelector.Width / 2);
        Canvas.SetTop(WheelSelector, r + Math.Sin(rad) * _s * r - WheelSelector.Height / 2);

        ScheduleSave();
    }

    /// <summary>Same drawing as the title-bar logo: rounded square + cursor arrow.</summary>
    private static BitmapSource RenderLogo(int size, Color background, Color foreground)
    {
        double k = size / 26.0;
        var arrow = new GeometryGroup { Transform = new MatrixTransform(k, 0, 0, k, 9 * k, 5.5 * k) };
        arrow.Children.Add(Geometry.Parse("M 0,0 L 0,13 L 3.5,9.8 L 6,15 L 8,14 L 5.6,9 L 10,9 Z"));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(background), null, new Rect(0, 0, size, size), 7 * k, 7 * k);
            dc.DrawGeometry(new SolidColorBrush(foreground), null, arrow);
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private void SetAccentFromHsv() => SetAccent(ThemeManager.FromHsv(_h, _s, _v), keepHsv: true);

    private void Wheel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Wheel.CaptureMouse();
        PickFromWheel(e.GetPosition(Wheel));
    }

    private void Wheel_MouseMove(object sender, MouseEventArgs e)
    {
        if (Wheel.IsMouseCaptured) PickFromWheel(e.GetPosition(Wheel));
    }

    private void Wheel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Wheel.ReleaseMouseCapture();

    private void PickFromWheel(Point p)
    {
        double r = WheelSize / 2;
        double dx = p.X - r, dy = p.Y - r;
        double dist = Math.Min(Math.Sqrt(dx * dx + dy * dy), r);
        double h = Math.Atan2(dy, dx) * 180 / Math.PI;
        _h = h < 0 ? h + 360 : h;
        _s = dist / r;
        if (_v < 0.15) _v = 1; // picking on the wheel with brightness at 0 would show nothing
        SetAccentFromHsv();
    }

    private void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingColor || !_ready) return;
        _v = e.NewValue;
        SetAccentFromHsv();
    }

    private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingColor || !_ready) return;
        if (HexBox.Text.TrimStart('#').Length == 6 && ThemeManager.TryParseHex(HexBox.Text, out var c))
            SetAccent(c, fromHex: true);
    }

    private void HexBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ClearFocus();
    }

    private void HexBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _syncingColor = true;
        HexBox.Text = ThemeManager.ToHex(ThemeManager.Accent);
        _syncingColor = false;
    }

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex } && ThemeManager.TryParseHex(hex, out var c)) SetAccent(c);
    }

    private void ResetColor_Click(object sender, RoutedEventArgs e) => SetAccent(ThemeManager.Parse(AppSettings.DefaultAccent));

    /// <summary>HSV wheel: hue = angle (red on the right, clockwise), saturation = distance from centre.</summary>
    private static BitmapSource BuildWheelBitmap()
    {
        const int n = 360; // 2x the displayed size for crisp edges on HiDPI
        double r = n / 2.0;
        var px = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                double dx = x + 0.5 - r, dy = y + 0.5 - r;
                double d = Math.Sqrt(dx * dx + dy * dy);
                double alpha = Math.Clamp(r - d, 0, 1); // 1 px anti-aliased edge
                if (alpha <= 0) continue;
                double h = Math.Atan2(dy, dx) * 180 / Math.PI;
                if (h < 0) h += 360;
                var c = ThemeManager.FromHsv(h, Math.Min(d / r, 1), 1);
                int i = (y * n + x) * 4;
                px[i] = c.B;
                px[i + 1] = c.G;
                px[i + 2] = c.R;
                px[i + 3] = (byte)(alpha * 255);
            }
        }
        var bmp = BitmapSource.Create(n, n, 192, 192, PixelFormats.Bgra32, null, px, n * 4);
        bmp.Freeze();
        return bmp;
    }

    // ================================================================== live refresh

    private void RefreshLive()
    {
        // Rolling 1-second CPS measurement.
        double now = _clock.Elapsed.TotalSeconds;
        long total = _engine.TotalClicks;
        _samples.Enqueue((now, total));
        while (_samples.Count > 1 && now - _samples.Peek().t > 1.0) _samples.Dequeue();
        var (t0, c0) = _samples.Peek();
        double cps = now - t0 > 0.05 ? Math.Max(0, (total - c0) / (now - t0)) : 0;

        LiveCpsText.Text = cps.ToString("0");

        UpdateStatus(_engine.IsActive, _engine.State, _settings.HotkeyVk, "ACTIF",
                     StatusDot, StatusText, StartButton, StartText, ref _lastStatusKey);

        string held = KeyName(_settings.HoldKeyVk).ToUpperInvariant();
        UpdateStatus(_holder.IsActive, _holder.State, _settings.HoldHotkeyVk, $"ACTIF — {held} MAINTENUE",
                     HoldStatusDot, HoldStatusText, HoldStartButton, HoldStartText, ref _lastHoldStatusKey);
    }

    /// <summary>Status line + start/stop button of one tab (clicker or key hold).</summary>
    private void UpdateStatus(bool active, EngineState state, int hotkeyVk, string activeText,
                              Ellipse dot, TextBlock label, Button button, TextBlock buttonText, ref string last)
    {
        string key = KeyName(hotkeyVk).ToUpperInvariant();

        string statusKey, text, brushKey;
        if (_capturing)
        {
            statusKey = "capture"; text = "CHOIX D'UNE TOUCHE… (ÉCHAP = ANNULER)"; brushKey = "AmberBrush";
        }
        else if (!active)
        {
            statusKey = "idle" + key; text = $"PRÊT — {key} POUR LANCER"; brushKey = "DimBrush";
        }
        else
        {
            statusKey = state + activeText;
            (text, brushKey) = state switch
            {
                EngineState.Clicking => (activeText, "GreenBrush"),
                EngineState.PausedOwnWindow => (_engine.RobloxOnly ? "EN ATTENTE — PASSE SUR ROBLOX" : "EN ATTENTE — PASSE SUR TON JEU", "AmberBrush"),
                EngineState.PausedNotRoblox => ("PAUSE — ROBLOX N'EST PAS ACTIF", "AmberBrush"),
                _ => ("DÉMARRAGE…", "AmberBrush"),
            };
        }

        if (statusKey == last) return;
        last = statusKey;

        label.Text = text;
        dot.SetResourceReference(Shape.FillProperty, brushKey);
        label.SetResourceReference(TextBlock.ForegroundProperty, brushKey == "DimBrush" ? "MutedBrush" : brushKey);

        button.IsEnabled = !_capturing;
        if (active)
        {
            button.SetResourceReference(BackgroundProperty, "RedBrush");
            button.Foreground = Brushes.White;
            buttonText.Text = "Arrêter";
        }
        else
        {
            button.ClearValue(BackgroundProperty);
            button.ClearValue(ForegroundProperty);
            buttonText.Text = "Démarrer";
        }
    }
}
