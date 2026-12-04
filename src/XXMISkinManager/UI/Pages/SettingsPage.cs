using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class SettingsPage : UserControl, IPage
{
    private readonly StackPanel _panel = new() { Spacing = 14, Padding = new Thickness(20, 8, 24, 24), MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };

    public SettingsPage()
    {
        Content = new ScrollViewer { Content = _panel };
    }

    public void OnShown(object? param) => Render();

    private static Border Section(string title, params UIElement[] items)
    {
        var col = Ui.Col(10, Ui.Header(title));
        foreach (var i in items) col.Children.Add(i);
        return Ui.Card(col);
    }

    private static Grid Line(string title, string desc, UIElement action)
    {
        var g = Ui.Grid("*,Auto", null, 16);
        g.Add(Ui.Col(2, Ui.Text(title, 14, true), Ui.Text(desc, 12, false, true, true)).At(0), ((FrameworkElement)action).At(1));
        return g;
    }

    private void Render()
    {
        _panel.Children.Clear();
        _panel.Children.Add(Ui.Title("設定"));
        var s = Settings.Current;

        var games = Ui.Col(8);
        foreach (var g in s.Games)
        {
            var game = g;
            var cur = Settings.Game?.Id == g.Id;
            var launch = g.LaunchMode switch
            {
                "xxmi" => $"XXMI（{g.XxmiImporter}）",
                "custom" => "自訂指令",
                _ => "不從本程式啟動",
            };
            var info = Ui.Col(2,
                Ui.Text(g.Name + (cur ? "（目前）" : ""), 15, true),
                Ui.Text($"Mods：{g.ModsRoot}", 12, false, true, true),
                Ui.Text($"匯入器資料夾：{(g.ImporterRoot.Length > 0 ? g.ImporterRoot : "—")}　·　啟動：{launch}　·　分類：{string.Join("、", g.Categories.Select(c => c.Name))}", 12, false, true, true));
            var btns = Ui.Row(6);
            if (!cur) btns.Children.Add(Ui.Btn("切換", Glyph.Accept, () => Settings.SelectGame(game.Id)));
            btns.Children.Add(Ui.IconBtn(Glyph.Edit, "編輯", () => Ui.Safe(async () =>
            {
                if (await GameEditDialog.RunAsync(game)) Render();
            })));
            btns.Children.Add(Ui.IconBtn(Glyph.Delete, "從清單移除（不會刪除任何檔案）", () => Ui.Safe(async () =>
            {
                if (!await Dialogs.Confirm("移除遊戲", $"要從清單移除「{game.Name}」嗎？\nmod 檔案不會被刪除，之後可以再新增回來。", "移除")) return;
                s.Games.Remove(game);
                if (s.CurrentGameId == game.Id) s.CurrentGameId = s.Games.FirstOrDefault()?.Id;
                Settings.Save();
                MainWindow.Current.FillGames();
                Settings.RaiseGameChanged();
                Render();
            })));
            var row = Ui.Grid("*,Auto", null, 10);
            row.Add(info.At(0), btns.At(1));
            games.Children.Add(row);
        }
        if (s.Games.Count == 0) games.Children.Add(Ui.Text("還沒有遊戲。", 13, false, true));
        _panel.Children.Add(Section("遊戲",
            games,
            Ui.Row(8,
                Ui.Btn("新增遊戲", Glyph.Add, () => Ui.Safe(async () => { if (await GameEditDialog.RunAsync(null)) Render(); }), accent: true),
                Ui.Btn("從 JASM 匯入…", Glyph.Import, () => Ui.Safe(MiscDialogs.ImportJasm)),
                Ui.Btn("匯入 JASM 角色資料到目前遊戲…", Glyph.Download, () => Ui.Safe(MiscDialogs.ImportJasmCharacters)),
                Ui.Btn("分類管理…", Glyph.Setting, () => Ui.Safe(CategoriesDialog.RunAsync)))));

        _panel.Children.Add(Section("Mod 管理",
            Line("自動分類", "把未分類（以及 Others 裡）的 mod 依名稱與角色別名移到對應角色。",
                Ui.Btn("開始", Glyph.Lightning, () => Ui.Safe(async () =>
                {
                    var (moved, left) = await MainWindow.Current.RunBusy("自動分類中…", () => AppState.Mutate(l => l.AutoSort(), null, false));
                    Notify.Success("自動分類完成", $"移動 {moved} 個，{left} 個無法判斷");
                }))),
            Line("清理空資料夾", "刪除 Mods 裡完全沒有檔案的資料夾（會先列出讓你確認）。",
                Ui.Btn("清理…", Glyph.Clear, () => Ui.Safe(MiscDialogs.CleanEmpty))),
            Line("停用全部 mod", "所有 mod 加上 DISABLED_。",
                Ui.Btn("停用…", Glyph.Power, () => Ui.Safe(MiscDialogs.DisableAll))),
            Line("匯出 / 備份", "把 mod 複製到另一個資料夾，可以保留結構、移除設定檔、改變開關狀態。",
                Ui.Btn("匯出…", Glyph.Export, () => Ui.Safe(MiscDialogs.Export))),
            Line("垃圾桶", "刪除的 mod 會先移到這裡，需要時可以搬回去。",
                Ui.Btn("開啟", Glyph.Folder, () => Ui.Safe(() =>
                {
                    var g = Settings.RequireGame;
                    Directory.CreateDirectory(AppPaths.Trash(g.Id));
                    ModActions.OpenFolder(AppPaths.Trash(g.Id));
                })))));

        var auto = new ToggleSwitch { IsOn = s.AutoF10 };
        auto.Toggled += (_, _) =>
        {
            s.AutoF10 = auto.IsOn;
            Settings.Save();
        };
        var admin = GameInput.IsAdmin
            ? (UIElement)Ui.Text("目前以系統管理員身分執行", 13, false, true)
            : Ui.Btn("以系統管理員身分重新啟動", Glyph.Admin, () => Ui.Safe(GameInput.RestartAsAdmin));
        _panel.Children.Add(Section("F10 重新載入",
            Line("開關 mod 後自動送出 F10", "開關 mod、套用預設組合、修改按鍵後，自動切到遊戲視窗送出 F10，再切回來。", auto),
            Line("系統管理員", "如果遊戲以系統管理員身分執行，本程式也要以系統管理員身分執行，F10 才送得進去。\n注意：以系統管理員執行時，Windows 不允許從檔案總管拖放檔案進來。", admin)));

        var upd = new ToggleSwitch { IsOn = s.UpdateCheckEnabled };
        upd.Toggled += (_, _) =>
        {
            s.UpdateCheckEnabled = upd.IsOn;
            Settings.Save();
        };
        _panel.Children.Add(Section("Mod 更新檢查",
            Line("自動檢查 GameBanana 更新", "啟動時與每 2 小時檢查一次，只檢查有 GameBanana 網址、且超過 1 小時沒檢查的 mod。", upd)));

        var size = Ui.Text(Names.FormatSize(GameBanana.CacheSize()), 13, true);
        var limit = new NumberBox { Value = s.CacheLimitGb, Minimum = 0.5, Maximum = 500, SmallChange = 1, Width = 120, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        limit.ValueChanged += (_, _) =>
        {
            if (double.IsNaN(limit.Value)) return;
            s.CacheLimitGb = limit.Value;
            Settings.Save();
        };
        var enc = Ui.Combo("", ["自動（先試 GBK，再試 Big5）", "Big5 優先"], s.ZipEncoding == "big5" ? 1 : 0, 240);
        enc.SelectionChanged += (_, _) =>
        {
            s.ZipEncoding = enc.SelectedIndex == 1 ? "big5" : "auto";
            Settings.Save();
        };
        _panel.Children.Add(Section("下載與解壓縮",
            Line("下載快取", "從 GameBanana 下載的壓縮檔會保留，超過上限時從最久沒用的開始刪除（GB）。",
                Ui.Row(8, size, limit,
                    Ui.Btn("開啟", Glyph.Folder, () => Ui.Safe(() =>
                    {
                        Directory.CreateDirectory(AppPaths.DownloadCache);
                        ModActions.OpenFolder(AppPaths.DownloadCache);
                    })),
                    Ui.Btn("清空", Glyph.Delete, () => Ui.Safe(async () =>
                    {
                        if (!await Dialogs.Confirm("清空下載快取", "要刪除所有已下載的壓縮檔嗎？", "清空")) return;
                        await Task.Run(() => { if (Directory.Exists(AppPaths.DownloadCache)) Directory.Delete(AppPaths.DownloadCache, true); });
                        Render();
                    })))),
            Line("壓縮檔中文檔名", "舊的 zip 沒有標記編碼時，中文檔名要用哪種編碼解讀（解壓後檔名變亂碼時再調整）。", enc)));

        var theme = Ui.Combo("", ["深色", "淺色", "跟隨 Windows"], s.Theme switch { "Light" => 1, "Default" => 2, _ => 0 }, 160);
        theme.SelectionChanged += (_, _) =>
        {
            s.Theme = theme.SelectedIndex switch { 1 => "Light", 2 => "Default", _ => "Dark" };
            Settings.Save();
            Notify.Info("主題已變更", "重新啟動程式後生效");
        };
        var remSize = new ToggleSwitch { IsOn = s.RememberWindowSize };
        remSize.Toggled += (_, _) => { s.RememberWindowSize = remSize.IsOn; Settings.Save(); };
        var remPos = new ToggleSwitch { IsOn = s.RememberWindowPosition };
        remPos.Toggled += (_, _) => { s.RememberWindowPosition = remPos.IsOn; Settings.Save(); };
        _panel.Children.Add(Section("外觀與視窗",
            Line("主題", "變更後需要重新啟動。", theme),
            Line("記住視窗大小", "關閉時保存視窗大小。", remSize),
            Line("記住視窗位置", "關閉時保存視窗位置。", remPos)));

        var links = Ui.Row(8);
        if (AppInfo.RepoUrl.Length > 0)
            links.Children.Add(Ui.Btn("GitHub 專案頁面", Glyph.OpenWeb, () => Ui.Safe(() => ModActions.OpenUrl(AppInfo.RepoUrl)),
                "說明文件、更新版本、問題回報"));
        links.Children.Add(Ui.Btn("JASM", Glyph.OpenWeb, () => Ui.Safe(() => ModActions.OpenUrl(AppInfo.JasmUrl)), "本專案參考的原始專案"));
        links.Children.Add(Ui.Btn("XXMI Launcher", Glyph.OpenWeb, () => Ui.Safe(() => ModActions.OpenUrl(AppInfo.XxmiUrl))));
        _panel.Children.Add(Section("關於",
            Ui.Row(10, Ui.Text(AppInfo.Name, 18, true), Ui.Text($"v{AppInfo.Version}", 14, false, true)),
            Ui.Text("給 XXMI / 3DMigoto 遊戲使用的造型 mod 管理器，不限遊戲，透過 XXMI Launcher 啟動遊戲。", 13, false, false, true),
            Ui.Text("本專案根據 JASM（Just Another Skin Manager，作者 Jorixon）的功能與操作方式獨立重新製作，" +
                    "沒有包含 JASM 的原始碼。mod 設定檔（.JASM_ModConfig.json）與預設組合的格式和 JASM 相同，可以互相沿用。" +
                    "角色資料可以從 JASM 的公開資料庫下載。", 13, false, false, true),
            Ui.Text("這是非官方的粉絲專案，與 JASM、XXMI，以及各遊戲的開發商沒有任何關係。使用 mod 可能違反遊戲的使用條款，請自行承擔風險。",
                12, false, true, true),
            Ui.Text("以 PolyForm Noncommercial License 1.0.0 授權釋出，只允許非商業用途。使用的第三方元件與授權列在發佈檔案中的 THIRD-PARTY-NOTICES.md。", 12, false, true, true),
            links,
            Ui.Divider(),
            Ui.Text($"資料資料夾：{AppPaths.Data}", 12, false, true, true),
            Ui.Row(8,
                Ui.Btn("開啟資料資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(AppPaths.Data))),
                Ui.Btn("開啟 log", Glyph.Folder, () => Ui.Safe(() =>
                {
                    Directory.CreateDirectory(AppPaths.Logs);
                    ModActions.OpenFolder(AppPaths.Logs);
                })))));
    }
}
