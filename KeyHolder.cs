using System.Diagnostics;

namespace Pa2Click;

/// <summary>
/// Simulates keeping a finger on a keyboard key: one key-down when it starts, optional
/// auto-repeat key-downs (same delay/rate as the Windows keyboard settings, like a real
/// long press), and a key-up when it stops. Uses scan codes so games reading raw
/// keyboard input see it too. The key is released whenever input is not allowed
/// (Pa2Click in front, or Roblox not in front with "Roblox only"), and on exit.
/// </summary>
public sealed class KeyHolder : IDisposable
{
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _wake = new(false);
    private readonly ForegroundGate _gate = new();
    private readonly Native.INPUT[] _input = new Native.INPUT[1];
    private readonly long _repeatDelayMs;
    private readonly long _repeatIntervalMs;

    private volatile bool _disposed;
    private volatile bool _active;

    /// <summary>Virtual-key code of the key to hold. Default: E.</summary>
    public volatile int Vk = 0x45;
    public volatile bool Repeat = true;
    public volatile EngineState State = EngineState.Idle;

    public bool RobloxOnly { get => _gate.RobloxOnly; set => _gate.RobloxOnly = value; }
    public IntPtr OwnWindow { get => _gate.OwnWindow; set => _gate.OwnWindow = value; }
    public bool IsActive => _active;

    /// <param name="keyboardDelay">Windows "repeat delay" setting, 0 (250 ms) to 3 (1 s).</param>
    /// <param name="keyboardSpeed">Windows "repeat rate" setting, 0 (~2.5/s) to 31 (~30/s).</param>
    public KeyHolder(int keyboardDelay = 1, int keyboardSpeed = 31)
    {
        _repeatDelayMs = (Math.Clamp(keyboardDelay, 0, 3) + 1) * 250;
        double ratePerSec = 2.5 + Math.Clamp(keyboardSpeed, 0, 31) * (27.5 / 31.0);
        _repeatIntervalMs = (long)Math.Round(1000 / ratePerSec);

        _input[0].type = Native.INPUT_KEYBOARD;
        _thread = new Thread(Loop) { IsBackground = true, Name = "Pa2Click key holder", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void SetActive(bool active)
    {
        _active = active;
        _wake.Set(); // wake the loop either way so a release happens immediately
    }

    private void Loop()
    {
        var sw = Stopwatch.StartNew();
        int heldVk = 0;
        long downAt = 0, lastRepeat = 0;
        Native.timeBeginPeriod(1); // 1 ms sleeps so the repeat rate is accurate

        try
        {
            while (!_disposed)
            {
                long now = sw.ElapsedMilliseconds;
                bool active = _active;
                var gate = active ? _gate.Check(now) : EngineState.Idle;
                bool want = active && gate == EngineState.Clicking;
                int vk = Vk;

                State = active ? gate : EngineState.Idle;

                // Release when stopping, pausing, or when the chosen key changed.
                if (heldVk != 0 && (!want || heldVk != vk))
                {
                    Send(heldVk, up: true);
                    heldVk = 0;
                }

                if (want && heldVk == 0)
                {
                    Send(vk, up: false);
                    heldVk = vk;
                    downAt = lastRepeat = now;
                }
                else if (want && Repeat && now - downAt >= _repeatDelayMs && now - lastRepeat >= _repeatIntervalMs)
                {
                    Send(vk, up: false); // auto-repeat, like a real held key
                    lastRepeat = now;
                }

                if (active)
                {
                    Thread.Sleep(5);
                }
                else
                {
                    _wake.Reset();
                    if (!_active) _wake.Wait(250);
                }
            }
        }
        finally
        {
            if (heldVk != 0) Send(heldVk, up: true); // never leave a key stuck
            Native.timeEndPeriod(1);
        }
    }

    private void Send(int vk, bool up)
    {
        uint scan = Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC_EX);
        ref var ki = ref _input[0].u.ki;
        ki.wVk = 0;
        ki.wScan = 0;
        ki.dwFlags = up ? Native.KEYEVENTF_KEYUP : 0;

        if ((scan & 0xFF) != 0)
        {
            ki.wScan = (ushort)(scan & 0xFF);
            ki.dwFlags |= Native.KEYEVENTF_SCANCODE;
            if ((scan & 0xFF00) is 0xE000 or 0xE100) ki.dwFlags |= Native.KEYEVENTF_EXTENDEDKEY;
        }
        else
        {
            ki.wVk = (ushort)vk; // no scan code for this key: fall back to the virtual key
        }

        Native.SendInput(1, _input, Native.InputSize);
    }

    public void Dispose()
    {
        _disposed = true;
        _active = false;
        _wake.Set();
        _thread.Join(500);
    }
}
