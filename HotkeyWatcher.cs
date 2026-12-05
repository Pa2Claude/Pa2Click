namespace Pa2Click;

/// <summary>
/// Polls the hotkeys with GetAsyncKeyState so they work globally (even while Roblox has focus).
/// Supports keyboard keys and mouse side buttons, several hotkeys at once (they may be the
/// same key), and a capture mode to let the user pick a new key.
/// </summary>
public sealed class HotkeyWatcher : IDisposable
{
    private readonly Thread _thread;
    private readonly bool[] _prev = new bool[256];
    private volatile bool _disposed;
    private volatile bool _capturing;
    private volatile bool _captureInit;
    private volatile bool _captureKeyboardOnly;
    private volatile int[] _watched = Array.Empty<int>();

    /// <summary>Raised on the watcher thread when a watched key goes down.</summary>
    public event Action<int>? KeyPressed;

    /// <summary>Raised on the watcher thread with the captured VK, or -1 if cancelled (Esc).</summary>
    public event Action<int>? KeyCaptured;

    public HotkeyWatcher()
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = "Pa2Click hotkeys", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void SetWatched(params int[] vks) => _watched = vks.Where(v => v is > 0 and < 256).Distinct().ToArray();

    /// <param name="keyboardOnly">Refuse mouse buttons (used for the key to hold).</param>
    public void BeginCapture(bool keyboardOnly = false)
    {
        _captureKeyboardOnly = keyboardOnly;
        _captureInit = true;
        _capturing = true;
    }

    private static bool IsDown(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    private bool Excluded(int vk) =>
        vk is 0x01 or 0x02 or 0x03 or 0x04            // left/right/middle mouse: we click with them
        || (_captureKeyboardOnly && vk is 0x05 or 0x06); // side buttons, when a keyboard key is required

    private void Loop()
    {
        while (!_disposed)
        {
            if (_capturing)
            {
                if (_captureInit)
                {
                    for (int vk = 1; vk < 255; vk++) _prev[vk] = IsDown(vk);
                    _captureInit = false;
                }

                for (int vk = 1; vk < 255; vk++)
                {
                    if (Excluded(vk)) continue;
                    bool down = IsDown(vk);
                    if (down && !_prev[vk])
                    {
                        _prev[vk] = true; // currently held: it must be released before it can fire
                        _capturing = false;
                        KeyCaptured?.Invoke(vk == 0x1B ? -1 : vk);
                        break;
                    }
                    _prev[vk] = down;
                }
            }
            else
            {
                foreach (int vk in _watched)
                {
                    bool down = IsDown(vk);
                    if (down && !_prev[vk]) KeyPressed?.Invoke(vk);
                    _prev[vk] = down;
                }
            }

            Thread.Sleep(4);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _thread.Join(200);
    }
}
