using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Forms;

public static class MiscDialogs
{
    public static async Task Randomize()
    {
        var lib = AppState.RequireLib;
        var checks = lib.Game.Categories.Select(c => Ui.Check(c.Name, true)).ToList();
        var allowNone = Ui.Check("允許「都不啟用」（某些角色可能沒有任何 mod 啟用）", false);
        var body = Ui.Col(8, Ui.Text("每個角色（每個造型）會隨機只啟用一個 mod。要隨機哪些分類？", 14, false, false, true));
        foreach (var c in checks) body.Children.Add(c);
        body.Children.Add(allowNone);
        if (await Dialogs.Show("隨機切換 mod", body, "隨機切換") != ContentDialogResult.Primary) return;
        var ids = lib.Game.Categories.Where((c, i) => checks[i].IsChecked == true).Select(c => c.Id).ToList();
        var none = allowNone.IsChecked == true;
        var n = await MainWindow.Current.RunBusy("隨機切換中…", () => AppState.Mutate(l => l.Randomize(ids, none)));
        Notify.Success("已隨機切換", $"變更了 {n} 個 mod");
    }

    public static async Task Export()
    {
        var lib = AppState.RequireLib;
        var dest = Ui.Box("匯出到哪個資料夾", "");
        var browse = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var d = Picker.Folder("選擇匯出資料夾");
            if (d != null) dest.Text = d;
        });
        browse.VerticalAlignment = VerticalAlignment.Bottom;
        var keep = Ui.Check("保留「分類\\角色\\mod」資料夾結構", true);
        var remove = Ui.Check("移除管理器設定檔（.JASM_*、.xsm_*）", false);
        var only = Ui.Check("只匯出啟用中的 mod", false);
        var status = new RadioButtons { Header = "匯出後 mod 的開關狀態" };
        status.Items.Add("維持原狀");
        status.Items.Add("全部啟用（移除 DISABLED_）");
        status.Items.Add("全部停用（加上 DISABLED_）");
        status.SelectedIndex = 0;
        var body = Ui.Col(10,
            Ui.Text("把所有 mod 複製到另一個資料夾（原本的 mod 不會被移動或刪除）。", 14, false, false, true),
            Ui.Grid("*,Auto", null, 8).Add(dest.At(0), browse.At(1)), keep, remove, only, status);
        body.Width = 560;
        if (await Dialogs.Show("匯出 / 備份 mod", body, "匯出", validate: () =>
                string.IsNullOrWhiteSpace(dest.Text) ? "請選擇匯出資料夾" : null) != ContentDialogResult.Primary) return;
        var st = status.SelectedIndex switch { 1 => Library.ExportStatus.EnableAll, 2 => Library.ExportStatus.DisableAll, _ => Library.ExportStatus.Keep };
        var (path, k, rm, on) = (dest.Text, keep.IsChecked == true, remove.IsChecked == true, only.IsChecked == true);
        var (count, d) = await MainWindow.Current.RunBusy("匯出中…", () => Task.Run(() => lib.Export(path, k, rm, st, on)));
        Notify.Success("匯出完成", $"{count} 個 mod → {d}");
        ModActions.OpenFolder(d);
    }

    public static async Task CleanEmpty()
    {
        var lib = AppState.RequireLib;
        var dirs = await Task.Run(lib.FindEmptyFolders);
        if (dirs.Count == 0)
        {
            Notify.Success("沒有空資料夾");
            return;
        }
        var text = string.Join("\n", dirs.Select(d => Path.GetRelativePath(lib.ModsRoot, d)));
        var box = new TextBox { Text = text, IsReadOnly = true, AcceptsReturn = true, MaxHeight = 360, Width = 560 };
        if (await Dialogs.Show($"刪除 {dirs.Count} 個空資料夾", Ui.Col(8,
                Ui.Text("以下資料夾裡完全沒有檔案（例如 JASM 為每個角色建立、但從來沒放 mod 的資料夾）：", 14, false, false, true), box),
                "刪除") != ContentDialogResult.Primary) return;
        var n = await AppState.Mutate(l => l.DeleteFolders(dirs), null, false);
        Notify.Success("已刪除空資料夾", $"{n} 個");
    }

    public static async Task DisableAll()
    {
        if (!await Dialogs.Confirm("停用全部 mod", "要停用這個遊戲的所有 mod 嗎？（可以用預設組合還原）", "全部停用")) return;
        await MainWindow.Current.RunBusy("停用中…", () => AppState.Mutate(l => l.DisableAllMods()));
        Notify.Success("已停用全部 mod");
    }

    public static async Task<List<ModEntry>> PickMods(string title, bool multi, Func<ModEntry, bool>? filter = null)
    {
        var lib = AppState.RequireLib;
        var all = lib.AllMods().Where(m => filter?.Invoke(m) ?? true)
            .OrderBy(m => m.Owner.DisplayName, StringComparer.CurrentCulture).ThenBy(m => m.DisplayName).ToList();
        var list = new ListView { SelectionMode = multi ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Single, Height = 420 };
        var search = new TextBox { PlaceholderText = "搜尋 mod 或角色…" };
        var shown = new List<ModEntry>();
        void Fill()
        {
            var q = search.Text.Trim();
            list.Items.Clear();
            shown.Clear();
            foreach (var m in all)
            {
                if (q.Length > 0 && !m.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !m.Owner.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !m.Folder.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                shown.Add(m);
                list.Items.Add(Ui.Row(10,
                    Images.Thumb(m.Image, m.DisplayName, 64, 40, 128, 4, 16),
                    Ui.Col(0, Ui.Text(m.DisplayName, 14, true), Ui.Text($"{m.Owner.DisplayName}　·　{(m.Enabled ? "啟用中" : "停用")}　·　加入 {m.Added:yyyy/MM/dd}", 12, false, true))));
            }
        }
        search.TextChanged += (_, _) => Fill();
        Fill();
        var body = Ui.Col(8, search, list);
        body.Width = 620;
        if (await Dialogs.Show(title, body, "選擇") != ContentDialogResult.Primary) return new();
        return list.SelectedItems.Select(i => list.Items.IndexOf(i)).Where(i => i >= 0 && i < shown.Count).Select(i => shown[i]).ToList();
    }

    public static async Task<bool> CreatePreset()
    {
        var ps = AppState.RequirePresets;
        var name = Ui.Box("名稱", $"組合 {DateTime.Now:MMdd-HHmm}");
        var empty = Ui.Check("建立空的組合（不包含目前啟用的 mod）", false);
        var prefs = Ui.Check("同時保存目前的按鍵狀態（d3dx_user.ini）", true);
        var body = Ui.Col(10, name, empty, prefs);
        body.Width = 440;
        if (await Dialogs.Show("新增預設組合", body, "建立", validate: () => string.IsNullOrWhiteSpace(name.Text) ? "請輸入名稱" : null)
            != ContentDialogResult.Primary) return false;
        var (pn, pe, pp) = (name.Text.Trim(), empty.IsChecked == true, prefs.IsChecked == true);
        await Task.Run(() => ps.Create(pn, pe, pp));
        Notify.Success("已建立預設組合", pn);
        return true;
    }

    public static async Task ResetPreferences()
    {
        var lib = AppState.RequireLib;
        var game = Settings.RequireGame;
        var onlyEnabled = Ui.Check("只重設啟用中的 mod", true);
        var alsoIni = Ui.Check("同時清除 d3dx_user.ini 裡的狀態", false);
        var body = Ui.Col(10, Ui.Text("清除 mod 設定裡保存的按鍵狀態（Preferences）。", 14, false, false, true), onlyEnabled, alsoIni);
        if (await Dialogs.Show("重設按鍵狀態", body, "重設") != ContentDialogResult.Primary) return;
        var mods = lib.AllMods().Where(m => onlyEnabled.IsChecked != true || m.Enabled).ToList();
        var clearIni = alsoIni.IsChecked == true;
        await AppState.Mutate(_ =>
        {
            UserIni.ResetMods(mods);
            if (clearIni) UserIni.Clear(game, mods);
        }, null, clearIni);
        Notify.Success("已重設按鍵狀態", $"{mods.Count} 個 mod");
    }

    public static async Task ImportJasm()
    {
        var found = JasmImport.Discover();
        var gameBox = Ui.Combo("JASM 裡的遊戲", found.Select(f => f.ToString()), 0, 520);
        var dataRoot = Ui.Box("JASM 資料資料夾", JasmImport.JasmAppData);
        var reload = Ui.Btn("重新搜尋", Glyph.Refresh, () =>
        {
            found = JasmImport.Discover(dataRoot.Text.Trim());
            gameBox.Items.Clear();
            foreach (var f in found) gameBox.Items.Add(f.ToString());
            if (found.Count > 0) gameBox.SelectedIndex = 0;
        });
        var browseData = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var d = Picker.Folder("選擇 JASM 資料資料夾（%LOCALAPPDATA%\\JASM）");
            if (d != null) dataRoot.Text = d;
        });
        var install = Ui.Box("JASM 程式資料夾（選填，留空會自動從 JASM 的 GitHub 下載角色資料）", "",
            "有 JASM - Just Another Skin Manager.exe 的資料夾");
        var browseInstall = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var d = Picker.Folder("選擇 JASM 程式資料夾");
            if (d != null) install.Text = d;
        });
        browseInstall.VerticalAlignment = VerticalAlignment.Bottom;
        browseData.VerticalAlignment = VerticalAlignment.Bottom;
        var charData = Ui.Check("匯入角色資料（完整角色清單、名稱、別名、頭像、屬性與圖示、稀有度、造型）", true);
        var lang = Ui.Combo("角色名稱語言", ["英文（JASM 預設）", "簡體中文（JASM 只提供簡體）"], 0, 260);
        var overwriteChar = Ui.Check("覆蓋已經存在的角色資料", false);
        var emptyFolders = Ui.Check("和 JASM 一樣顯示完整角色清單（沒有 mod 的角色也建立資料夾，武器除外）", true);
        var presets = Ui.Check("匯入預設組合", true);
        var overwritePresets = Ui.Check("覆蓋同名的預設組合", false);

        var body = Ui.Col(10,
            Ui.Text("JASM 的 Mods 資料夾會直接沿用（mod 設定檔格式相同，不會搬動任何 mod）。", 14, false, false, true),
            Ui.Grid("*,Auto,Auto", null, 8).Add(dataRoot.At(0), browseData.At(1), reload.At(2).Margin(0, 26, 0, 0)),
            gameBox,
            Ui.Grid("*,Auto", null, 8).Add(install.At(0), browseInstall.At(1)),
            charData, lang, overwriteChar, emptyFolders, presets, overwritePresets);
        body.Width = 640;
        if (found.Count == 0) body.Children.Insert(1, new InfoBar
        {
            IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Warning, Title = "找不到 JASM 資料",
            Message = "請確認這台電腦用過 JASM，或手動選擇 JASM 資料資料夾後按「重新搜尋」。",
        });

        if (await Dialogs.Show("從 JASM 匯入", body, "匯入", validate: () =>
                gameBox.SelectedIndex < 0 || gameBox.SelectedIndex >= found.Count ? "請選擇要匯入的遊戲" : null, maxWidth: 760)
            != ContentDialogResult.Primary) return;

        var src = found[gameBox.SelectedIndex];
        var opt = new JasmImport.Options
        {
            ImportCharacterData = charData.IsChecked == true,
            Language = lang.SelectedIndex == 1 ? "zh-cn" : "en",
            OverwriteCharacterData = overwriteChar.IsChecked == true,
            CreateEmptyCharacterFolders = emptyFolders.IsChecked == true,
            ImportPresets = presets.IsChecked == true,
            OverwritePresets = overwritePresets.IsChecked == true,
        };
        var rep = new MigrationReport();
        var installDir = string.IsNullOrWhiteSpace(install.Text) ? null : install.Text.Trim().Trim('"');
        await MainWindow.Current.RunBusy("從 JASM 匯入中…", () => Task.Run(() => JasmImport.Import(src, installDir, opt, rep)));
        MainWindow.Current.FillGames();
        Settings.RaiseGameChanged();
        await Dialogs.ShowReport("匯入完成", rep.ToString());
    }

    public static async Task ImportJasmCharacters()
    {
        var g = Settings.RequireGame;
        var lib = AppState.RequireLib;
        var keys = JasmImport.GameKeys;
        var guess = Math.Max(0, Array.IndexOf(keys, JasmImport.KeyForImporter(g.XxmiImporter) ?? "Genshin"));
        var gameBox = Ui.Combo("JASM 的哪個遊戲", keys.Select(k => JasmImport.GameName(k)), guess, 220);
        var source = new RadioButtons { Header = "資料來源" };
        source.Items.Add("從 JASM 的 GitHub 下載（建議，不需要 JASM 程式）");
        source.Items.Add("本機的 JASM 程式資料夾");
        source.SelectedIndex = 0;
        var install = Ui.Box("JASM 程式資料夾（有 JASM - Just Another Skin Manager.exe 的資料夾）", "");
        var browse = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var d = Picker.Folder("選擇 JASM 程式資料夾");
            if (d != null) install.Text = d;
        });
        browse.VerticalAlignment = VerticalAlignment.Bottom;
        var localRow = Ui.Grid("*,Auto", null, 8).Add(install.At(0), browse.At(1));
        localRow.Visibility = Visibility.Collapsed;
        source.SelectionChanged += (_, _) => localRow.Visibility = source.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        var lang = Ui.Combo("角色名稱語言", ["英文（JASM 預設）", "簡體中文（JASM 只提供簡體）"], 0, 260);
        var full = Ui.Check("和 JASM 一樣顯示完整角色清單（沒有 mod 的角色也建立資料夾，武器除外）", true);
        var overwrite = Ui.Check("覆蓋已經存在的角色資料（名稱、別名、屬性…）與頭像", false);
        var cats = string.Join("、", g.Categories.Select(c => $"{c.Name}（{(c.Folder.Length == 0 ? "Mods 根目錄" : c.Folder)}）"));
        var body = Ui.Col(10,
            Ui.Text($"把 JASM 的角色資料庫套用到「{g.Name}」：完整角色清單、名稱、別名、頭像、屬性與屬性圖示、稀有度、上線日期、遊戲內造型。\n" +
                    "mod 檔案不會被移動。角色會依資料夾名稱（JASM 的內部名稱，例如 albedo）對應。", 13, false, false, true),
            Ui.Text($"目前的分類：{cats}\nJASM 的角色會放進資料夾名稱為 Character 的分類，NPC / 物件 / 武器同理；沒有對應分類的會略過。", 12, false, true, true),
            gameBox, source, localRow, lang, full, overwrite);
        body.Width = 620;
        if (await Dialogs.Show("匯入 JASM 角色資料", body, "匯入", validate: () =>
                source.SelectedIndex == 1 && string.IsNullOrWhiteSpace(install.Text) ? "請選擇 JASM 程式資料夾" : null, maxWidth: 760)
            != ContentDialogResult.Primary) return;

        var key = keys[Math.Max(0, gameBox.SelectedIndex)];
        var opt = new JasmImport.Options
        {
            Language = lang.SelectedIndex == 1 ? "zh-cn" : "en",
            CreateEmptyCharacterFolders = full.IsChecked == true,
            OverwriteCharacterData = overwrite.IsChecked == true,
        };
        var useLocal = source.SelectedIndex == 1;
        var localDir = install.Text.Trim().Trim('"');
        var rep = new MigrationReport();
        await MainWindow.Current.RunBusy("匯入 JASM 角色資料…", () => AppState.MutateAsync(async l =>
        {
            string assets;
            if (useLocal)
                assets = JasmImport.AssetsDir(localDir, key) ?? throw new UserError("在這個資料夾裡找不到 Assets\\Games\\" + key);
            else
            {
                var progress = new Progress<string>(t => MainWindow.Current.SetBusy(t, null));
                assets = await JasmImport.DownloadAssets(key, progress);
            }
            JasmImport.ImportCharacterData(l, assets, opt, rep);
        }, null, false));
        await Dialogs.ShowReport("匯入完成", rep.ToString());
    }

    public static async Task<CommandDef?> EditCommand(CommandDef? existing)
    {
        var c = existing ?? new CommandDef();
        var name = Ui.Box("顯示名稱 *", c.Name);
        var exe = Ui.Box("執行檔 *", c.Exe, "例如 C:\\Windows\\notepad.exe");
        var exeBtn = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var f = Picker.File("選擇執行檔", Picker.Exe, Picker.All);
            if (f != null) exe.Text = f;
        });
        exeBtn.VerticalAlignment = VerticalAlignment.Bottom;
        var args = Ui.Box("參數", c.Args, "可以使用 {{TargetPath}}，執行時會換成 mod / 角色資料夾");
        var wd = Ui.Box("工作目錄", c.WorkDir, "空白 = 執行檔所在資料夾；也可以用 {{TargetPath}}");
        var admin = Ui.Check("以系統管理員身分執行", c.RunAsAdmin);
        var shell = Ui.Check("使用系統開啟（UseShellExecute）", c.UseShellExecute);
        var window = Ui.Check("顯示程式自己的視窗", c.CreateWindow);
        var kill = Ui.Check("本程式關閉時結束這個程序", c.KillOnExit);
        var preview = Ui.Text("", 12, false, true, true);
        void Upd() => preview.Text = "將執行：" + $"\"{exe.Text}\" {args.Text}".Trim();
        exe.TextChanged += (_, _) => Upd();
        args.TextChanged += (_, _) => Upd();
        Upd();
        var body = Ui.Col(10, name, Ui.Grid("*,Auto", null, 8).Add(exe.At(0), exeBtn.At(1)), args, wd, preview,
            Ui.Text("沒有勾選「使用系統開啟」和「顯示視窗」時，輸出會顯示在「自訂指令」頁面。", 12, false, true, true),
            admin, shell, window, kill);
        body.Width = 600;
        if (await Dialogs.Show(existing == null ? "新增指令" : "編輯指令", body, "儲存", validate: () =>
                string.IsNullOrWhiteSpace(name.Text) ? "請輸入名稱" : string.IsNullOrWhiteSpace(exe.Text) ? "請選擇執行檔" : null)
            != ContentDialogResult.Primary) return null;
        c.Name = name.Text.Trim();
        c.Exe = exe.Text.Trim().Trim('"');
        c.Args = args.Text.Trim();
        c.WorkDir = wd.Text.Trim();
        c.RunAsAdmin = admin.IsChecked == true;
        c.UseShellExecute = shell.IsChecked == true;
        c.CreateWindow = window.IsChecked == true;
        c.KillOnExit = kill.IsChecked == true;
        return c;
    }
}
