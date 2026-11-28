using System.Diagnostics;
using System.Text;

namespace Pa2Click;

public enum MouseButtonKind { Left, Right, Middle }

public enum EngineState { Idle, Clicking, PausedOwnWindow, PausedNotRoblox }

/// <summary>
/// Dedicated click thread tuned for Roblox:
/// - capped at <see cref="MaxCps"/>: Roblox reads input once per frame, so sending far more
///   events than that only piles them up in its queue (huge lag, clicks lost);
/// - press and release are sent separately (press held ~45% of the interval) so Roblox
///   sees the button actually down during a frame instead of a 0 ms tap;
/// - drift-free scheduling on a high-resolution waitable timer, no busy spinning, so it
///   doesn't steal CPU from the game.
/// </summary>
public sealed class ClickEngine : IDisposable
{
    public const int MaxCps = 240; // 1 click per frame at Roblox's highest FPS cap

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _wake = new(false);
    private readonly Native.INPUT[] _input = new Native.INPUT[1];
    private IntPtr _timer;

    private volatile bool _disposed;
    private volatile bool _active;
    private long _totalClicks;

    public volatile int Cps = 50;
    public volatile MouseButtonKind Button = MouseButtonKind.Left;
    public volatile bool RobloxOnly = true;
    public IntPtr OwnWindow;

    public volatile EngineState State = EngineState.Idle;

    public bool IsActive => _active;
    public long TotalClicks => Interlocked.Read(ref _totalClicks);

    public ClickEngine()
    {
        _input[0].type = Native.INPUT_MOUSE;
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest,
            Name = "Pa2Click engine",
        };
        _thread.Start();
    }

    public void SetActive(bool active)
    {
        _active = active;
        if (active) _wake.Set(); else _wake.Reset();
    }

    private void Loop()
    {
        Native.timeBeginPeriod(1);
        _timer = Native.CreateWaitableTimerExW(IntPtr.Zero, null, Native.CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, Native.TIMER_ALL_ACCESS);
        var sw = Stopwatch.StartNew();
        long freq = Stopwatch.Frequency;
        long next = 0;
        bool running = false;

        try
        {
            while (!_disposed)
            {
                if (!_active)
                {
                    State = EngineState.Idle;
                    running = false;
                    _wake.Wait(250);
                    continue;
                }

                var gate = CheckForeground(sw.ElapsedMilliseconds);
                if (gate != EngineState.Clicking)
                {
                    State = gate;
                    running = false;
                    Thread.Sleep(10);
                    continue;
                }

                State = EngineState.Clicking;
                long now = sw.ElapsedTicks;
                if (!running)
                {
                    next = now;
                    running = true;
                }

                double interval = (double)freq / Math.Clamp(Cps, 1, MaxCps);
                long hold = (long)Math.Min(interval * 0.45, freq * 0.025); // max 25 ms

                (uint down, uint up) = Button switch
                {
                    MouseButtonKind.Right => (Native.MOUSEEVENTF_RIGHTDOWN, Native.MOUSEEVENTF_RIGHTUP),
                    MouseButtonKind.Middle => (Native.MOUSEEVENTF_MIDDLEDOWN, Native.MOUSEEVENTF_MIDDLEUP),
                    _ => (Native.MOUSEEVENTF_LEFTDOWN, Native.MOUSEEVENTF_LEFTUP),
                };

                Send(down);
                try
                {
                    WaitUntil(sw, sw.ElapsedTicks + hold, ignoreActive: true);
                }
                finally
                {
                    Send(up); // always release, even when stopping mid-click
                }
                Interlocked.Increment(ref _totalClicks);

                next += (long)interval;
                now = sw.ElapsedTicks;
                if (now - next > freq / 20) next = now; // fell behind (game hitch): resync, never burst

                WaitUntil(sw, next);
            }
        }
        finally
        {
            if (_timer != IntPtr.Zero) Native.CloseHandle(_timer);
            Native.timeEndPeriod(1);
        }
    }

    private void Send(uint flags)
    {
        _input[0].mi.dwFlags = flags;
        Native.SendInput(1, _input, Native.InputSize);
    }

    private void WaitUntil(Stopwatch sw, long target, bool ignoreActive = false)
    {
        long freq = Stopwatch.Frequency;
        long maxChunk = freq / 20; // never block more than 50 ms so stopping is instant

        while (true)
        {
            if (!ignoreActive && (!_active || _disposed)) return;
            long remaining = target - sw.ElapsedTicks;
            if (remaining <= 0) return;
            SleepPrecise(Math.Min(remaining, maxChunk) * 10_000_000 / freq);
        }
    }

    private void SleepPrecise(long hundredNs)
    {
        if (_timer != IntPtr.Zero && hundredNs > 0)
        {
            long due = -hundredNs; // negative = relative
            if (Native.SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
            {
                Native.WaitForSingleObject(_timer, 1000);
                return;
            }
        }
        Thread.Sleep(1);
    }

    // ---- Foreground gating ----
    private long _lastCheckMs = long.MinValue / 2;
    private EngineState _lastGate = EngineState.Clicking;
    private IntPtr _cachedHwnd;
    private bool _cachedIsRoblox;

    private EngineState CheckForeground(long nowMs)
    {
        if (nowMs - _lastCheckMs < 30) return _lastGate;
        _lastCheckMs = nowMs;

        IntPtr fg = Native.GetForegroundWindow();
        EngineState gate;
        if (fg != IntPtr.Zero && fg == OwnWindow) gate = EngineState.PausedOwnWindow;
        else if (RobloxOnly && !IsRoblox(fg)) gate = EngineState.PausedNotRoblox;
        else gate = EngineState.Clicking;

        _lastGate = gate;
        return gate;
    }

    private bool IsRoblox(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (hwnd == _cachedHwnd) return _cachedIsRoblox;

        bool result;
        try
        {
            var sb = new StringBuilder(256);
            Native.GetWindowText(hwnd, sb, sb.Capacity);
            if (sb.ToString().Equals("Roblox", StringComparison.OrdinalIgnoreCase))
            {
                result = true;
            }
            else
            {
                Native.GetWindowThreadProcessId(hwnd, out uint pid);
                using var p = Process.GetProcessById((int)pid);
                result = p.ProcessName.StartsWith("Roblox", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            result = false;
        }

        _cachedHwnd = hwnd;
        _cachedIsRoblox = result;
        return result;
    }

    public void Dispose()
    {
        _disposed = true;
        _active = false;
        _wake.Set();
        _thread.Join(500);
    }
}
