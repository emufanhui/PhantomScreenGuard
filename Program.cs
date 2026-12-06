namespace PhantomScreenGuard;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        AppSettings.Load();
        L10n.Initialize(AppSettings.Current.Language);

        using var context = new TrayAppContext();
        Application.Run(context);
    }
}
