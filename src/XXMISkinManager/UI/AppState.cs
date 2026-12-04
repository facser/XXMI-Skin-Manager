using Microsoft.UI.Dispatching;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI;

public static class AppState
{
    public static DispatcherQueue? Dispatcher { get; set; }
    public static IntPtr Hwnd { get; set; }

    public static GameConfig? Game => Settings.Game;
    public static Library? Lib => Library.Current;
    public static PresetService? Presets { get; private set; }

    public static event Action<string?>? LibraryChanged;

    public static event Action? GameOpened;

    private static FileSystemWatcher? _watcher;
    private static DispatcherQueueTimer? _debounce;
    private static DispatcherQueueTimer? _updateTimer;
    private static readonly HashSet<string> Dirty = new(StringComparer.OrdinalIgnoreCase);
    private static bool _dirtyAll;
    private static DateTime _ignoreUntil = DateTime.MinValue;

    public static bool HasGame => Game != null && !string.IsNullOrWhiteSpace(Game.ModsRoot);

    public static Library RequireLib => Lib ?? throw new UserError("請先到「設定」新增遊戲");
    public static PresetService RequirePresets => Presets ?? throw new UserError("請先到「設定」新增遊戲");

    public static void RunOnUi(Action a)
    {
        if (Dispatcher == null || Dispatcher.HasThreadAccess) a();
        else Dispatcher.TryEnqueue(() => a());
    }

    public static async Task OpenGameAsync()
    {
        StopWatcher();
        var g = Game;
        if (g == null)
        {
            Library.Close();
            Presets = null;
            GameOpened?.Invoke();
            return;
        }
        var lib = Library.Open(g);
        Presets = new PresetService(g, lib);
        await Task.Run(lib.Scan);
        StartWatcher(g);
        GameOpened?.Invoke();
        LibraryChanged?.Invoke(null);
    }

    public static async Task RefreshAsync(string? key = null)
    {
        var lib = Lib;
        if (lib == null) return;
        if (key == null) await Task.Run(lib.Scan);
        else await Task.Run(() => lib.Rescan(key));
        LibraryChanged?.Invoke(key);
    }

    public static async Task<T> Mutate<T>(Func<Library, T> op, string? key = null, bool affectsGame = true)
    {
        var lib = RequireLib;
        _ignoreUntil = DateTime.Now.AddSeconds(30);
        try
        {
            var r = await Task.Run(() => op(lib));
            return r;
        }
        finally
        {
            _ignoreUntil = DateTime.Now.AddSeconds(1.5);
            await RefreshAsync(key);
            if (affectsGame) MaybeF10();
        }
    }

    public static async Task MutateAsync(Func<Library, Task> op, string? key = null, bool affectsGame = true)
    {
        var lib = RequireLib;
        _ignoreUntil = DateTime.Now.AddMinutes(10);
        try
        {
            await Task.Run(() => op(lib));
        }
        finally
        {
            _ignoreUntil = DateTime.Now.AddSeconds(1.5);
            await RefreshAsync(key);
            if (affectsGame) MaybeF10();
        }
    }

    public static Task Mutate(Action<Library> op, string? key = null, bool affectsGame = true) =>
        Mutate<bool>(l => { op(l); return true; }, key, affectsGame);

    public static void MaybeF10()
    {
        if (Settings.Current.AutoF10) _ = SendF10Async(false);
    }

    public static async Task SendF10Async(bool report = true)
    {
        var g = Game;
        var h = Hwnd;
        var found = await Task.Run(() => GameInput.SendF10(g, h));
        if (report)
        {
            if (found) Notify.Success("已送出 F10", "3DMigoto 會重新載入 mod");
            else Notify.Info("已送出 F10", "沒有找到遊戲視窗；如果遊戲沒有重新載入，請切到遊戲再按 F10");
        }
    }

    private static void StartWatcher(GameConfig g)
    {
        if (!Directory.Exists(g.ModsRoot)) return;
        try
        {
            _watcher = new FileSystemWatcher(g.ModsRoot)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName,
                InternalBufferSize = 64 * 1024,
            };
            _watcher.Created += OnFs;
            _watcher.Deleted += OnFs;
            _watcher.Renamed += OnFs;
            _watcher.Error += (_, _) => Mark(null);
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) { Log.Warn("無法監看 Mods 資料夾：" + e.Message); }
    }

    private static void StopWatcher()
    {
        if (_watcher == null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _watcher = null;
    }

    private static void OnFs(object sender, FileSystemEventArgs e)
    {
        if (DateTime.Now < _ignoreUntil) return;
        var name = Path.GetFileName(e.FullPath);
        if (name.StartsWith(".JASM_") || name.StartsWith(".xsm_") || name.EndsWith(".tmp") || name.EndsWith(".part")) return;
        var g = Game;
        if (g == null) return;
        string? key = null;
        try
        {
            var lib = Lib;
            if (lib != null)
            {
                foreach (var c in lib.Characters.Where(c => !c.IsLoose))
                {
                    if (FileOps.IsInside(e.FullPath, c.FullPath) && !Names.SameText(Path.GetFullPath(e.FullPath), Path.GetFullPath(c.FullPath)))
                    {
                        key = c.Key;
                        break;
                    }
                }
            }
        }
        catch { }
        Mark(key);
    }

    private static void Mark(string? key)
    {
        lock (Dirty)
        {
            if (key == null) _dirtyAll = true;
            else Dirty.Add(key);
        }
        RunOnUi(() =>
        {
            if (Dispatcher == null) return;
            if (_debounce == null)
            {
                _debounce = Dispatcher.CreateTimer();
                _debounce.Interval = TimeSpan.FromMilliseconds(900);
                _debounce.IsRepeating = false;
                _debounce.Tick += async (_, _) => await FlushDirty();
            }
            _debounce.Stop();
            _debounce.Start();
        });
    }

    private static async Task FlushDirty()
    {
        List<string> keys;
        bool all;
        lock (Dirty)
        {
            keys = Dirty.ToList();
            all = _dirtyAll || keys.Count > 5;
            Dirty.Clear();
            _dirtyAll = false;
        }
        try
        {
            if (all) await RefreshAsync(null);
            else
                foreach (var k in keys) await RefreshAsync(k);
        }
        catch (Exception e) { Log.Warn("自動重新整理失敗：" + e.Message); }
    }

    public static void StartUpdateTimer()
    {
        if (Dispatcher == null) return;
        _updateTimer?.Stop();
        _updateTimer = Dispatcher.CreateTimer();
        _updateTimer.Interval = TimeSpan.FromSeconds(20);
        _updateTimer.IsRepeating = false;
        _updateTimer.Tick += async (t, _) =>
        {
            t.Interval = UpdateChecker.Interval;
            UpdateChecker.NextCheck = DateTime.Now + UpdateChecker.Interval;
            t.Start();
            await RunUpdateCheck(false, null);
        };
        UpdateChecker.NextCheck = DateTime.Now.AddSeconds(20);
        _updateTimer.Start();
    }

    public static async Task<int> RunUpdateCheck(bool force, IEnumerable<ModEntry>? mods)
    {
        if (!force && !Settings.Current.UpdateCheckEnabled) return 0;
        var g = Game;
        var lib = Lib;
        if (g == null || lib == null) return 0;
        try
        {
            var n = await UpdateChecker.Check(g, mods ?? lib.AllMods(), force);
            if (n > 0)
            {
                Notify.Info("發現 mod 更新", $"有 {n} 個 mod 在 GameBanana 有新檔案，請到「通知」查看");
                LibraryChanged?.Invoke(null);
            }
            return n;
        }
        catch (Exception e)
        {
            Log.Warn("更新檢查失敗：" + e.Message);
            return 0;
        }
    }
}
