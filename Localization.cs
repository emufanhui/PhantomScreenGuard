using System.Globalization;

namespace PhantomScreenGuard;

internal static class L10n
{
    public const string Auto = "";
    public const string ZhCN = "zh-CN";
    public const string EnUS = "en-US";

    private static readonly Dictionary<string, string> Zh = new()
    {
        ["TrayText"] = "PhantomScreenGuard - 假屏桌面防护",
        ["Pause"] = "暂停防护 (Ctrl+Alt+Shift+C)",
        ["Resume"] = "恢复防护 (Ctrl+Alt+Shift+C)",
        ["EnableGuard"] = "启用防护",
        ["PhantomTarget"] = "假屏目标",
        ["PrimaryTag"] = " [主屏]",
        ["AutoSecondary"] = "自动选择非主屏",
        ["ConfineCursor"] = "限制鼠标在主屏",
        ["RescueWindows"] = "救援窗口回主屏",
        ["KeepAudioAlive"] = "保持 HDMI 音频活跃（{0}）",
        ["AudioStatusOff"] = "未启用",
        ["AudioStatusRunning"] = "运行中",
        ["AudioStatusRetry"] = "等待重试",
        ["AudioDevices"] = "音频输出设备",
        ["SystemDefault"] = "系统默认设备",
        ["SystemDefaultPrefix"] = "系统默认 - ",
        ["RescueNow"] = "立即救援一次",
        ["RunAtLogin"] = "开机自启动",
        ["OpenLog"] = "打开日志",
        ["Exit"] = "退出",
        ["Language"] = "语言 / Language",
        ["LanguageAuto"] = "跟随系统 (Auto)",
        ["LanguageZh"] = "简体中文",
        ["LanguageEn"] = "English",
        ["BalloonTitle"] = "PhantomScreenGuard",
        ["BalloonPaused"] = "已暂停，鼠标限制已解除。",
        ["BalloonResumed"] = "已恢复防护。",
        ["BalloonAudioOn"] = "持续静音已开启。",
        ["BalloonAudioOff"] = "持续静音已关闭。",
        ["LogNotFound"] = "日志文件尚未生成。",
        ["OpenLogFailed"] = "打开日志失败：",
        ["HotkeyFailed"] = "注册热键 Ctrl+Alt+Shift+C 失败，可能已被其它程序占用。",
        ["DisplayChanged"] = "检测到显示配置变化，重新应用防护。",
        ["RunAtLoginFailed"] = "设置开机自启动失败：",
        ["NoSecondary"] = "没有可用的非主显示器，已跳过限制。",
        ["MovedWindows"] = "移动了 {0} 个窗口离开 {1}",
        ["ClipFailed"] = "限制鼠标失败：",
        ["RescuedWindow"] = "救援窗口：{0} [{1}] -> 主屏",
        ["EnumAudioFailed"] = "枚举音频设备失败：",
        ["AudioStarted"] = "持续静音已启动：",
        ["AudioStartFailed"] = "持续静音启动失败：",
        ["DefaultAudioChanged"] = "默认音频设备已变化，重建静音流：{0} -> {1}",
        ["SystemResumed"] = "系统从睡眠恢复，重建静音流。",
        ["SessionMissing"] = "未检测到本进程的音频会话，重建静音流。",
        ["NoRenderDevice"] = "没有可用的渲染音频设备。",
        ["NoAudioFormat"] = "WASAPI 无法初始化任何候选静音格式。"
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["TrayText"] = "PhantomScreenGuard - Phantom Display Guard",
        ["Pause"] = "Pause guard (Ctrl+Alt+Shift+C)",
        ["Resume"] = "Resume guard (Ctrl+Alt+Shift+C)",
        ["EnableGuard"] = "Enable guard",
        ["PhantomTarget"] = "Phantom display target",
        ["PrimaryTag"] = " [primary]",
        ["AutoSecondary"] = "Auto: non-primary display",
        ["ConfineCursor"] = "Confine cursor to primary",
        ["RescueWindows"] = "Rescue windows to primary",
        ["KeepAudioAlive"] = "Keep HDMI audio alive ({0})",
        ["AudioStatusOff"] = "Off",
        ["AudioStatusRunning"] = "Running",
        ["AudioStatusRetry"] = "Retrying",
        ["AudioDevices"] = "Audio output device",
        ["SystemDefault"] = "System default device",
        ["SystemDefaultPrefix"] = "System default - ",
        ["RescueNow"] = "Rescue now",
        ["RunAtLogin"] = "Start with Windows",
        ["OpenLog"] = "Open log",
        ["Exit"] = "Exit",
        ["Language"] = "语言 / Language",
        ["LanguageAuto"] = "Follow system (Auto)",
        ["LanguageZh"] = "简体中文",
        ["LanguageEn"] = "English",
        ["BalloonTitle"] = "PhantomScreenGuard",
        ["BalloonPaused"] = "Paused; cursor restriction released.",
        ["BalloonResumed"] = "Guard resumed.",
        ["BalloonAudioOn"] = "Continuous silence enabled.",
        ["BalloonAudioOff"] = "Continuous silence disabled.",
        ["LogNotFound"] = "The log file has not been created yet.",
        ["OpenLogFailed"] = "Failed to open log: ",
        ["HotkeyFailed"] = "Failed to register hotkey Ctrl+Alt+Shift+C; it may be in use.",
        ["DisplayChanged"] = "Display configuration changed; reapplying guard.",
        ["RunAtLoginFailed"] = "Failed to set start-with-Windows: ",
        ["NoSecondary"] = "No non-primary display found; skipped confinement.",
        ["MovedWindows"] = "Moved {0} window(s) away from {1}",
        ["ClipFailed"] = "Failed to confine cursor: ",
        ["RescuedWindow"] = "Rescued window: {0} [{1}] -> primary",
        ["EnumAudioFailed"] = "Failed to enumerate audio devices: ",
        ["AudioStarted"] = "Continuous silence started: ",
        ["AudioStartFailed"] = "Failed to start continuous silence: ",
        ["DefaultAudioChanged"] = "Default audio device changed; restarting silence stream: {0} -> {1}",
        ["SystemResumed"] = "System resumed from sleep; restarting silence stream.",
        ["SessionMissing"] = "Active audio session for this process not found; restarting silence stream.",
        ["NoRenderDevice"] = "No available render audio device.",
        ["NoAudioFormat"] = "WASAPI could not initialize any candidate silence format."
    };

    public static string CurrentLanguage { get; private set; } = EnUS;

    public static void Initialize(string preferred)
    {
        CurrentLanguage = Normalize(preferred) ?? DetectSystemLanguage();
    }

    public static string DetectSystemLanguage()
    {
        var cultures = new[]
        {
            CultureInfo.CurrentUICulture,
            CultureInfo.CurrentCulture,
            CultureInfo.InstalledUICulture
        };

        foreach (var culture in cultures)
        {
            string normalized = Normalize(culture?.Name);
            if (normalized != null)
                return normalized;
        }

        return EnUS;
    }

    public static bool IsAuto(string preferred) =>
        string.IsNullOrWhiteSpace(preferred) ||
        preferred.Equals(Auto, StringComparison.OrdinalIgnoreCase);

    public static string Get(string key, params object[] args)
    {
        var dictionary = CurrentLanguage == ZhCN ? Zh : En;

        if (!dictionary.TryGetValue(key, out string value))
            value = En.TryGetValue(key, out string fallback) ? fallback : key;

        return args.Length == 0 ? value : string.Format(value, args);
    }

    private static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return ZhCN;

        if (name.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            return EnUS;

        return null;
    }
}
