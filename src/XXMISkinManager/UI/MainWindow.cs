using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Pages;
using Windows.System;

namespace XXMISkinManager.UI;

public interface IPage
{
    void OnShown(object? param);
    void OnHidden() { }
}

public sealed class MainWindow : Window
{
    public static new MainWindow Current { get; private set; } = null!;

    private readonly Grid _root;
    private readonly NavigationView _nav;
    private readonly Border _host = new();
    private readonly StackPanel _toasts;
    private readonly Grid _busy;
    private readonly TextBlock _busyText;
    private readonly ProgressBar _busyBar;
    private readonly ComboBox _gameBox = new() { MinWidth = 200, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _autoF10;
    private readonly Dictionary<string, FrameworkElement> _pages = new();
    private string _currentKey = "";
    private bool _fillingGames;
    private int _busyCount;

    public MainWindow()
    {
        Current = this;
        Title = AppInfo.Name;
        try { SystemBackdrop = new MicaBackdrop(); } catch { }
        ExtendsContentIntoTitleBar = true;
        try
        {
            var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(icon)) AppWindow.SetIcon(icon);
        }
        catch { }

        var titleBar = Ui.Grid("Auto,*");
        titleBar.Height = 36;
        titleBar.Padding = new Thickness(16, 0, 0, 0);
        var title = Ui.Row(10, Ui.Icon(Glyph.Library, 14), Ui.Text(AppInfo.Name, 12, false, true));
        titleBar.Add(title.At(0));

        _autoF10 = Ui.Check("開關 mod 後自動 F10", Settings.Current.AutoF10, v =>
        {
            Settings.Current.AutoF10 = v;
            Settings.Save();
        });
        _autoF10.Tip("開關 mod、套用預設組合後自動送出 F10，讓 3DMigoto 重新載入");
        _gameBox.SelectionChanged += (_, _) =>
        {
            if (_fillingGames || _gameBox.SelectedIndex < 0) return;
            var games = Settings.Current.Games;
            if (_gameBox.SelectedIndex < games.Count) Settings.SelectGame(games[_gameBox.SelectedIndex].Id);
        };
        var launch = Ui.Btn("啟動遊戲", Glyph.Play, () => Ui.Safe(() =>
        {
            Xxmi.Launch(Settings.RequireGame);
            Notify.Info("正在啟動遊戲", Settings.RequireGame.LaunchMode == "xxmi" ? "透過 XXMI Launcher 啟動" : "");
        }), "用 XXMI Launcher（或自訂指令）啟動遊戲", accent: true);
        var f10 = Ui.Btn("F10 重新載入", Glyph.Refresh, () => Ui.Safe(() => AppState.SendF10Async()), "讓 3DMigoto 重新載入 mod（F10）");
        var adminText = GameInput.IsAdmin
            ? Ui.Row(4, Ui.Icon(Glyph.Admin, 14), Ui.Text("系統管理員", 12, false, true))
            : new StackPanel();
        var toolbar = Ui.Grid("Auto,*,Auto", null, 12);
        toolbar.Padding = new Thickness(20, 10, 20, 10);
        toolbar.Add(
            Ui.Row(10, Ui.Text("遊戲", 14, false, true), _gameBox).At(0),
            Ui.Row(10, adminText, _autoF10, f10, launch).At(2));

        var content = Ui.Grid(null, "Auto,*");
        content.Add(toolbar.At(0, 0), _host.At(0, 1));

        _nav = new NavigationView
        {
            PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            IsSettingsVisible = true,
            OpenPaneLength = 210,
            Content = content,
            IsPaneToggleButtonVisible = true,
        };
        AddNav("角色總覽", Glyph.Home, "characters");
        AddNav("Mod 總覽", Glyph.List, "overview");
        AddNav("預設組合", Glyph.Preset, "presets");
        AddNav("角色管理", Glyph.Person, "manager");
        AddNav("自訂指令", Glyph.Command, "commands");
        AddNav("通知", Glyph.Bell, "notifications");
        _nav.ItemInvoked += (_, e) =>
        {
            if (e.IsSettingsInvoked) Navigate("settings");
            else if (e.InvokedItemContainer?.Tag is string key) Navigate(key);
        };

        _toasts = new StackPanel
        {
            Spacing = 8, Width = 420, Margin = new Thickness(0, 0, 24, 24),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
        };
        _busyText = Ui.Text("", 15);
        _busyText.HorizontalAlignment = HorizontalAlignment.Center;
        _busyBar = new ProgressBar { IsIndeterminate = true, Width = 320 };
        var busyCard = Ui.Card(Ui.Col(14, new ProgressRing { IsActive = true, Width = 40, Height = 40 }, _busyText, _busyBar), 28);
        busyCard.HorizontalAlignment = HorizontalAlignment.Center;
        busyCard.VerticalAlignment = VerticalAlignment.Center;
        busyCard.Background = Ui.Res("SolidBackgroundFillColorBaseBrush");
        _busy = new Grid { Background = Ui.Rgb(110, 0, 0, 0), Visibility = Visibility.Collapsed };
        _busy.Children.Add(busyCard);

        _root = Ui.Grid(null, "Auto,*");
        _root.RequestedTheme = Settings.Current.Theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        _root.Add(titleBar.At(0, 0), _nav.At(0, 1), _toasts.At(0, 0, 1, 2), _busy.At(0, 0, 1, 2));
        Content = _root;
        SetTitleBar(titleBar);

        var acc = new KeyboardAccelerator { Key = VirtualKey.F10 };
        acc.Invoked += (_, a) =>
        {
            a.Handled = true;
            Ui.Safe(() => AppState.SendF10Async());
        };
        _root.KeyboardAccelerators.Add(acc);

        Notify.Posted += item => AppState.RunOnUi(() => ShowToast(item));
        Settings.GameChanged += () => AppState.RunOnUi(() => Ui.Safe(async () =>
        {
            FillGames();
            await RunBusy("讀取 mod 中…", AppState.OpenGameAsync);
            Navigate(AppState.HasGame ? "characters" : "welcome");
        }));

        RestoreWindow();
        AppWindow.Closing += (_, _) => SaveWindow();
        Closed += (_, _) => Commands.KillOnExit();
        _root.Loaded += async (_, _) => await StartAsync();
    }

    private async Task StartAsync()
    {
        Dialogs.Root = _root.XamlRoot;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Picker.Owner = hwnd;
        AppState.Hwnd = hwnd;
        AppState.Dispatcher = DispatcherQueue;
        FillGames();
        try
        {
            await RunBusy("讀取 mod 中…", AppState.OpenGameAsync);
        }
        catch (Exception e) { Notify.Error(e, "讀取 mod 失敗"); }
        Navigate(AppState.HasGame ? "characters" : "welcome");
        AppState.StartUpdateTimer();
        _ = Task.Run(() => GameBanana.TrimCache(Settings.Current.CacheLimitGb));
    }

    private void AddNav(string text, string glyph, string key)
    {
        _nav.MenuItems.Add(new NavigationViewItem { Content = text, Icon = Ui.Icon(glyph), Tag = key });
    }

    public void FillGames()
    {
        _fillingGames = true;
        _gameBox.Items.Clear();
        foreach (var g in Settings.Current.Games) _gameBox.Items.Add(g.Name);
        var cur = Settings.Game;
        _gameBox.SelectedIndex = cur == null ? -1 : Settings.Current.Games.IndexOf(cur);
        _gameBox.PlaceholderText = "尚未新增遊戲";
        _fillingGames = false;
    }

    private FrameworkElement Page(string key)
    {
        if (_pages.TryGetValue(key, out var p)) return p;
        p = key switch
        {
            "welcome" => new WelcomePage(),
            "characters" => new CharactersPage(),
            "detail" => new CharacterDetailPage(),
            "overview" => new ModsOverviewPage(),
            "presets" => new PresetsPage(),
            "manager" => new CharacterManagerPage(),
            "commands" => new CommandsPage(),
            "notifications" => new NotificationsPage(),
            "settings" => new SettingsPage(),
            _ => throw new ArgumentException(key),
        };
        _pages[key] = p;
        return p;
    }

    public void Navigate(string key, object? param = null)
    {
        try
        {
            if (_host.Child is IPage old) old.OnHidden();
            var page = Page(key);
            _currentKey = key;
            _host.Child = page;
            SelectNav(key);
            ((IPage)page).OnShown(param);
        }
        catch (Exception e) { Notify.Error(e, "開啟頁面失敗"); }
    }

    private void SelectNav(string key)
    {
        var navKey = key == "detail" ? "characters" : key;
        if (navKey == "settings")
        {
            _nav.SelectedItem = _nav.SettingsItem;
            return;
        }
        foreach (var i in _nav.MenuItems.OfType<NavigationViewItem>())
        {
            if (Equals(i.Tag, navKey))
            {
                if (!Equals(_nav.SelectedItem, i)) _nav.SelectedItem = i;
                return;
            }
        }
        _nav.SelectedItem = null;
    }

    public string CurrentPageKey => _currentKey;

    public async Task RunBusy(string text, Func<Task> work)
    {
        ShowBusy(text);
        try { await work(); }
        finally { HideBusy(); }
    }

    public async Task<T> RunBusy<T>(string text, Func<Task<T>> work)
    {
        ShowBusy(text);
        try { return await work(); }
        finally { HideBusy(); }
    }

    public void ShowBusy(string text)
    {
        _busyCount++;
        _busyText.Text = text;
        _busyBar.IsIndeterminate = true;
        _busy.Visibility = Visibility.Visible;
    }

    public void SetBusy(string text, double? progress)
    {
        AppState.RunOnUi(() =>
        {
            _busyText.Text = text;
            if (progress == null) _busyBar.IsIndeterminate = true;
            else
            {
                _busyBar.IsIndeterminate = false;
                _busyBar.Value = progress.Value * 100;
            }
        });
    }

    public void HideBusy()
    {
        _busyCount = Math.Max(0, _busyCount - 1);
        if (_busyCount == 0) _busy.Visibility = Visibility.Collapsed;
    }

    private void ShowToast(NotifyItem item)
    {
        var bar = new InfoBar
        {
            Title = item.Title,
            Message = item.Message,
            IsOpen = true,
            Severity = item.Level switch
            {
                NotifyLevel.Success => InfoBarSeverity.Success,
                NotifyLevel.Warning => InfoBarSeverity.Warning,
                NotifyLevel.Error => InfoBarSeverity.Error,
                _ => InfoBarSeverity.Informational,
            },
            Background = Ui.Res("SolidBackgroundFillColorBaseBrush"),
        };
        bar.Closed += (_, _) => _toasts.Children.Remove(bar);
        _toasts.Children.Add(bar);
        while (_toasts.Children.Count > 4) _toasts.Children.RemoveAt(0);
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(item.Level == NotifyLevel.Error ? 12 : item.Level == NotifyLevel.Warning ? 8 : 4.5);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => _toasts.Children.Remove(bar);
        timer.Start();
    }

    private void RestoreWindow()
    {
        var s = Settings.Current;
        try
        {
            var w = s.RememberWindowSize ? Math.Max(900, s.WindowWidth) : 1440;
            var h = s.RememberWindowSize ? Math.Max(600, s.WindowHeight) : 900;
            AppWindow.Resize(new Windows.Graphics.SizeInt32(w, h));
            if (s.RememberWindowPosition && s.WindowX != int.MinValue && s.WindowY != int.MinValue)
                AppWindow.Move(new Windows.Graphics.PointInt32(s.WindowX, s.WindowY));
        }
        catch (Exception e) { Log.Warn("還原視窗大小失敗：" + e.Message); }
    }

    private void SaveWindow()
    {
        try
        {
            var s = Settings.Current;
            if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
            {
                s.WindowWidth = AppWindow.Size.Width;
                s.WindowHeight = AppWindow.Size.Height;
                s.WindowX = AppWindow.Position.X;
                s.WindowY = AppWindow.Position.Y;
            }
            Settings.Save();
        }
        catch { }
    }
}
