using Microsoft.UI.Xaml;
using XXMISkinManager.Core;
using XXMISkinManager.UI;

namespace XXMISkinManager;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        switch (Settings.Current.Theme)
        {
            case "Light": RequestedTheme = ApplicationTheme.Light; break;
            case "Dark": RequestedTheme = ApplicationTheme.Dark; break;
        }
        UnhandledException += (_, e) =>
        {
            Log.Error(e.Exception, "未處理的錯誤");
            e.Handled = true;
            try { Notify.Error(e.Exception); } catch { }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "背景工作錯誤");
            e.SetObserved();
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Directory.CreateDirectory(AppPaths.Data);
        InstallSource.CleanupTemp();

        var argv = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(argv, "--game");
        if (i >= 0 && i + 1 < argv.Length)
        {
            var g = Settings.Current.Games.FirstOrDefault(x =>
                Names.SameText(x.Id, argv[i + 1]) || Names.SameText(x.Name, argv[i + 1]));
            if (g != null)
            {
                Settings.Current.CurrentGameId = g.Id;
                Settings.Save();
            }
        }

        _window = new MainWindow();
        _window.Activate();
    }
}
