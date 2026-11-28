using System.Diagnostics;
using System.Windows;

namespace Pa2Click;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Native.DisablePowerThrottling();
        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
        }
        catch
        {
            // Not critical.
        }

        // Palette must exist before the window is built.
        ThemeManager.Apply();

        // Findable from the Windows search ("Pa2Click"), off the UI thread.
        var shortcutThread = new Thread(StartMenuShortcut.Ensure) { IsBackground = true };
        shortcutThread.SetApartmentState(ApartmentState.STA);
        shortcutThread.Start();
        base.OnStartup(e);
    }
}
