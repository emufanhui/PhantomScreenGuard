using System.Text.Json;

namespace PhantomScreenGuard;

internal sealed class AppSettings
{
    public bool Enabled { get; set; } = true;
    public string PhantomDevice { get; set; } = "";
    public bool ConfineCursor { get; set; } = true;
    public bool RescueWindows { get; set; } = true;
    public bool KeepAudioAlive { get; set; } = false;
    public string SoundDeviceId { get; set; } = "";
    public string Language { get; set; } = L10n.Auto;
    public int PollMs { get; set; } = 1000;

    private static string DirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhantomScreenGuard");

    private static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static AppSettings Current { get; private set; }

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            else
            {
                Current = new AppSettings();
            }
        }
        catch
        {
            Current = new AppSettings();
        }

        if (Current.PollMs < 250 || Current.PollMs > 10000)
            Current.PollMs = 1000;
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // 设置保存失败不影响本次运行。
        }
    }
}
