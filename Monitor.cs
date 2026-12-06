using System.Runtime.InteropServices;

namespace PhantomScreenGuard;

internal sealed class MonitorEntry
{
    public IntPtr Handle { get; init; }
    public string DeviceName { get; init; }
    public Win32.RECT Bounds { get; init; }
    public Win32.RECT WorkArea { get; init; }
    public bool IsPrimary { get; init; }

    public override string ToString()
    {
        string tag = IsPrimary ? L10n.Get("PrimaryTag") : "";
        return $"{DeviceName}  {Bounds.Width}x{Bounds.Height}  ({Bounds.Left},{Bounds.Top}){tag}";
    }
}

internal static class MonitorHelper
{
    public static List<MonitorEntry> Enum()
    {
        var list = new List<MonitorEntry>();

        Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdc, ref Win32.RECT rc, IntPtr data) =>
        {
            var info = new Win32.MONITORINFOEX();
            info.cbSize = Marshal.SizeOf(typeof(Win32.MONITORINFOEX));

            if (Win32.GetMonitorInfo(hMonitor, ref info))
            {
                list.Add(new MonitorEntry
                {
                    Handle = hMonitor,
                    DeviceName = info.szDevice,
                    Bounds = info.rcMonitor,
                    WorkArea = info.rcWork,
                    IsPrimary = info.IsPrimary
                });
            }

            return true;
        }, IntPtr.Zero);

        return list;
    }

    public static MonitorEntry GetPrimary(List<MonitorEntry> monitors) =>
        monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();

    public static MonitorEntry ResolvePhantom(List<MonitorEntry> monitors, string deviceName, bool saveResolved)
    {
        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            var fixedOne = monitors.FirstOrDefault(m =>
                string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));

            if (fixedOne != null && !fixedOne.IsPrimary)
                return fixedOne;
        }

        var secondary = monitors.FirstOrDefault(m => !m.IsPrimary);
        if (secondary != null && saveResolved && !string.IsNullOrWhiteSpace(deviceName))
        {
            AppSettings.Current.PhantomDevice = secondary.DeviceName;
            AppSettings.Save();
        }

        return secondary;
    }
}
