using System.Text;

namespace PhantomScreenGuard;

internal sealed class GuardResult
{
    public bool Clipped { get; set; }
    public int WindowsMoved { get; set; }
    public string Message { get; set; }
}

internal sealed class GuardEngine
{
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "Windows.UI.Core.CoreWindow"
    };

    private readonly IntPtr _ownWindow;

    public GuardEngine(IntPtr ownWindow)
    {
        _ownWindow = ownWindow;
    }

    public GuardResult ApplyOnce()
    {
        var result = new GuardResult();
        var settings = AppSettings.Current;

        var monitors = MonitorHelper.Enum();
        var primary = MonitorHelper.GetPrimary(monitors);
        var phantom = MonitorHelper.ResolvePhantom(monitors, settings.PhantomDevice, saveResolved: true);

        if (primary == null || phantom == null || primary.Handle == phantom.Handle)
        {
            result.Message = L10n.Get("NoSecondary");
            ReleaseCursor();
            return result;
        }

        if (settings.ConfineCursor)
            result.Clipped = ConstrainCursor(primary.Bounds);
        else
            ReleaseCursor();

        if (settings.RescueWindows)
            result.WindowsMoved = RescueWindows(primary, phantom);

        if (result.WindowsMoved > 0)
            Logger.Log(L10n.Get("MovedWindows", result.WindowsMoved, phantom.DeviceName));

        return result;
    }

    public void ReleaseCursor()
    {
        Win32.ClipCursor(IntPtr.Zero);
    }

    private static bool ConstrainCursor(Win32.RECT target)
    {
        try
        {
            if (Win32.GetClipCursor(out var current) && current.Equals(target))
                return false;

            if (!Win32.ClipCursor(ref target))
                return false;

            if (Win32.GetCursorPos(out var pos) &&
                (pos.X < target.Left || pos.X >= target.Right || pos.Y < target.Top || pos.Y >= target.Bottom))
            {
                Win32.SetCursorPos(target.Left + target.Width / 2, target.Top + target.Height / 2);
            }

            return true;
        }
        catch (Exception ex)
        {
            Logger.Log(L10n.Get("ClipFailed") + ex.Message);
            return false;
        }
    }

    private int RescueWindows(MonitorEntry primary, MonitorEntry phantom)
    {
        int moved = 0;
        var slot = 0;

        Win32.EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || hwnd == _ownWindow)
                return true;

            if (!Win32.IsWindowVisible(hwnd) || Win32.IsIconic(hwnd) || Win32.IsCloaked(hwnd))
                return true;

            string cls = Win32.GetClassName(hwnd);
            if (IgnoredClasses.Contains(cls))
                return true;

            if (!Win32.GetWindowRect(hwnd, out var rect))
                return true;

            if (rect.Width <= 0 || rect.Height <= 0)
                return true;

            int cx = rect.Left + rect.Width / 2;
            int cy = rect.Top + rect.Height / 2;

            bool centerOnPhantom =
                cx >= phantom.Bounds.Left && cx < phantom.Bounds.Right &&
                cy >= phantom.Bounds.Top && cy < phantom.Bounds.Bottom;

            if (!centerOnPhantom)
                return true;

            string title = Win32.GetWindowTitle(hwnd);
            if (string.IsNullOrWhiteSpace(title))
                return true;

            bool maximized = Win32.IsZoomed(hwnd);
            if (maximized)
                Win32.ShowWindow(hwnd, Win32.SW_RESTORE);

            var work = primary.WorkArea;
            int offset = 40 + (slot++ % 6) * 24;
            int x;
            int y;

            if (maximized)
            {
                x = work.Left + offset;
                y = work.Top + offset;
                int cxSize = Math.Max(200, Math.Min(rect.Width, work.Width - offset * 2));
                int cySize = Math.Max(200, Math.Min(rect.Height, work.Height - offset * 2));

                Win32.SetWindowPos(hwnd, IntPtr.Zero, x, y, cxSize, cySize,
                    Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
                Win32.ShowWindow(hwnd, Win32.SW_MAXIMIZE);
            }
            else
            {
                x = work.Left + offset;
                y = work.Top + offset;
                x = Math.Max(work.Left, Math.Min(x, work.Right - rect.Width));
                y = Math.Max(work.Top, Math.Min(y, work.Bottom - rect.Height));

                Win32.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0,
                    Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            }

            moved++;
            Logger.Log(L10n.Get("RescuedWindow", title, cls));
            return true;
        }, IntPtr.Zero);

        return moved;
    }
}

internal static class Logger
{
    private static readonly object Sync = new();
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PhantomScreenGuard",
        "guard.log");

    public static void Log(string message)
    {
        try
        {
            lock (Sync)
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}";

                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 200_000)
                    File.WriteAllText(FilePath, "");

                File.AppendAllText(FilePath, line);
            }
        }
        catch
        {
            // 日志失败不影响主功能。
        }
    }
}
