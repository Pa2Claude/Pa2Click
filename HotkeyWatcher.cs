namespace Pa2Click;

/// <summary>
/// Polls the hotkey with GetAsyncKeyState so it works globally (even while Roblox has focus),
/// supports keyboard keys and mouse side buttons, and gives both press and release (hold mode).
/// </summary>
public sealed class HotkeyWatcher : IDisposable
{
    private readonly Thread _thread;
    private volatile bool _disposed;
    private volatile bool _capturing;
    private volatile bool _captureInit;
    private readonly bool[] _prev = new bool[256];

    public volatile int Vk = 0x75; // F6

    /// <summary>Raised on the watcher thread: true = pressed, false = released.</summary>
    public event Action<bool>? KeyStateChanged;

    /// <summary>Raised on the watcher thread with the captured VK, or -1 if cancelled (Esc).</summary>
    public event Action<int>? KeyCaptured;

    public bool IsCapturing => _capturing;

    public HotkeyWatcher()
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = "Pa2Click hotkeys", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void BeginCapture()
    {
        _captureInit = true;
        _capturing = true;
    }

    private static bool IsDown(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    // Left/right/middle mouse are excluded: they are what we click with.
    private static bool Excluded(int vk) => vk is 0x01 or 0x02 or 0x04 or 0x03;

    private void Loop()
    {
        bool prev = false;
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
                        _capturing = false;
                        prev = true; // the new key is currently held: don't fire on it
                        KeyCaptured?.Invoke(vk == 0x1B ? -1 : vk);
                        break;
                    }
                    _prev[vk] = down;
                }
            }
            else
            {
                bool down = IsDown(Vk);
                if (down != prev)
                {
                    prev = down;
                    KeyStateChanged?.Invoke(down);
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
