using System.Diagnostics;
using System.Text;

namespace Pa2Click;

/// <summary>
/// Decides whether input may be sent right now: never into Pa2Click's own window, and
/// (optionally) only while Roblox is the foreground window. Result is cached for 30 ms.
/// One instance per worker thread (not thread-safe).
/// </summary>
internal sealed class ForegroundGate
{
    public IntPtr OwnWindow;
    public volatile bool RobloxOnly = true;

    private long _lastCheckMs = long.MinValue / 2;
    private EngineState _lastGate = EngineState.Clicking;
    private IntPtr _cachedHwnd;
    private bool _cachedIsRoblox;

    /// <summary>Returns <see cref="EngineState.Clicking"/> when input may be sent, otherwise the pause reason.</summary>
    public EngineState Check(long nowMs)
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
}
