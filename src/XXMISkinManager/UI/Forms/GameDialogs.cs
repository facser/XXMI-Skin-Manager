using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Forms;

public static class GameEditDialog
{
    private static Grid PathRow(TextBox box, Func<string?> browse)
    {
        var g = Ui.Grid("*,Auto", null, 8);
        var b = Ui.Btn("瀏覽…", Glyph.Folder, () =>
        {
            var p = browse();
            if (p != null) box.Text = p;
        });
        b.VerticalAlignment = VerticalAlignment.Bottom;
        return g.Add(box.At(0), b.At(1));
    }

    public static async Task<bool> RunAsync(GameConfig? existing)
    {
        var g = existing ?? new GameConfig();
        var isNew = existing == null;

        var name = Ui.Box("遊戲名稱", g.Name, "例如：明日方舟：終末地");
        var importers = Xxmi.Importers.Select(i => $"{i.Id}（{i.Game}）").ToList();
        var impBox = Ui.Combo("模型匯入器", importers, Math.Max(0, Array.FindIndex(Xxmi.Importers, i => Names.SameText(i.Id, g.XxmiImporter))), 260);
        var xxmiExe = Ui.Box("XXMI Launcher.exe 位置", g.XxmiExe.Length > 0 ? g.XxmiExe : Xxmi.FindLauncher() ?? "");
        var noGui = Ui.Check("不顯示 XXMI 視窗，直接啟動遊戲（--nogui）", g.XxmiNoGui);
        var importerRoot = Ui.Box("模型匯入器資料夾（有 d3dx.ini、d3dx_user.ini 的資料夾）", g.ImporterRoot);
        var modsRoot = Ui.Box("Mods 資料夾", g.ModsRoot);
        var custom = Ui.Box("自訂啟動指令", g.CustomLaunch, "例如：\"D:\\Game\\Launcher.exe\" 或捷徑 .lnk");
        var process = Ui.Box("遊戲程序名稱（選填，F10 前會先切到遊戲視窗）", g.GameProcess,
            "空白 = 依模型匯入器自動判斷，例如 Endfield.exe");
        var others = Ui.Box("未分類 mod 放到哪個角色資料夾", g.OthersFolder.Length > 0 ? g.OthersFolder : "Others");

        var mode = new RadioButtons { Header = "啟動方式" };
        mode.Items.Add("XXMI Launcher（建議）");
        mode.Items.Add("自訂指令");
        mode.Items.Add("不從本程式啟動");
        mode.SelectedIndex = g.LaunchMode switch { "custom" => 1, "none" => 2, _ => 0 };

        var layout = new RadioButtons { Header = "Mods 資料夾結構" };
        layout.Items.Add("單層：Mods\\角色\\mod（一般 XXMI 使用者）");
        layout.Items.Add("JASM 結構：Mods\\分類\\角色\\mod（角色 / NPC / 物件 / 武器）");
        layout.SelectedIndex = 0;

        var detect = Ui.Btn("依 XXMI 設定自動填入資料夾", Glyph.Lightning, () => Ui.Safe(() =>
        {
            if (!File.Exists(xxmiExe.Text)) throw new UserError("請先指定 XXMI Launcher.exe");
            var imp = Xxmi.Importers[Math.Max(0, impBox.SelectedIndex)];
            var (ir, mr) = Xxmi.Detect(xxmiExe.Text, imp.Id);
            if (ir == null) throw new UserError($"在 XXMI 設定中找不到 {imp.Id} 的資料夾，請先在 XXMI 裡安裝 {imp.Id}");
            importerRoot.Text = ir;
            if (mr != null) modsRoot.Text = mr;
            if (string.IsNullOrWhiteSpace(name.Text)) name.Text = imp.Game;
            if (mr != null && Directory.Exists(Path.Combine(mr, "Character"))) layout.SelectedIndex = 1;
            Notify.Success("已填入資料夾", ir);
        }));
        var findExe = Ui.Btn("自動尋找", Glyph.Search, () =>
        {
            var f = Xxmi.FindLauncher();
            if (f != null) xxmiExe.Text = f;
            else Notify.Warn("找不到 XXMI Launcher", "請手動選擇 XXMI Launcher.exe");
        });

        var xxmiPanel = Ui.Col(8,
            impBox,
            PathRow(xxmiExe, () => Picker.File("選擇 XXMI Launcher.exe", Picker.Exe)),
            Ui.Row(8, findExe, detect), noGui);
        var customPanel = Ui.Col(8, PathRow(custom, () => Picker.File("選擇啟動程式", Picker.Exe, Picker.All)));
        void UpdateMode()
        {
            customPanel.Visibility = mode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            noGui.Visibility = mode.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        mode.SelectionChanged += (_, _) => UpdateMode();
        UpdateMode();

        var body = Ui.Col(12,
            name, mode, xxmiPanel, customPanel,
            PathRow(importerRoot, () => Picker.Folder("選擇模型匯入器資料夾", importerRoot.Text)),
            PathRow(modsRoot, () => Picker.Folder("選擇 Mods 資料夾", modsRoot.Text)),
            process, others);
        if (isNew) body.Children.Add(layout);
        else body.Children.Add(Ui.Text("分類可以在「角色管理 → 分類管理」修改。", 12, false, true));
        body.Width = 640;

        var r = await Dialogs.Show(isNew ? "新增遊戲" : "編輯遊戲", body, "儲存", validate: () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) return "請輸入遊戲名稱";
            if (string.IsNullOrWhiteSpace(modsRoot.Text)) return "請選擇 Mods 資料夾";
            if (!Directory.Exists(modsRoot.Text))
            {
                try { Directory.CreateDirectory(modsRoot.Text); }
                catch { return "Mods 資料夾不存在，也無法建立"; }
            }
            if (mode.SelectedIndex == 0 && !File.Exists(xxmiExe.Text)) return "找不到 XXMI Launcher.exe（或改選其他啟動方式）";
            return null;
        }, maxWidth: 760);
        if (r != ContentDialogResult.Primary) return false;

        g.Name = name.Text.Trim();
        g.LaunchMode = mode.SelectedIndex switch { 1 => "custom", 2 => "none", _ => "xxmi" };
        g.XxmiImporter = Xxmi.Importers[Math.Max(0, impBox.SelectedIndex)].Id;
        g.XxmiExe = xxmiExe.Text.Trim().Trim('"');
        g.XxmiNoGui = noGui.IsChecked == true;
        g.CustomLaunch = custom.Text.Trim();
        g.ImporterRoot = importerRoot.Text.Trim().Trim('"');
        g.ModsRoot = modsRoot.Text.Trim().Trim('"');
        g.GameProcess = process.Text.Trim();
        g.OthersFolder = string.IsNullOrWhiteSpace(others.Text) ? "Others" : Names.Safe(others.Text);
        if (string.IsNullOrWhiteSpace(g.ImporterRoot)) g.ImporterRoot = Path.GetDirectoryName(g.ModsRoot.TrimEnd('\\')) ?? "";

        if (isNew)
        {
            g.Id = Settings.NewGameId(g.Name);
            g.Categories = layout.SelectedIndex == 1 ? Settings.JasmLayout() : Settings.FlatLayout();
            foreach (var c in g.Categories.Where(c => c.Folder.Length > 0))
                Directory.CreateDirectory(Path.Combine(g.ModsRoot, c.Folder));
            Settings.Current.Games.Add(g);
            Settings.Current.CurrentGameId = g.Id;
        }
        Settings.Save();
        MainWindow.Current.FillGames();
        if (isNew || Settings.Current.CurrentGameId == g.Id) Settings.RaiseGameChanged();
        return true;
    }
}

public static class CategoriesDialog
{
    public static async Task RunAsync()
    {
        var game = Settings.RequireGame;
        var rows = game.Categories.Select(c => new CategoryConfig { Id = c.Id, Name = c.Name, Folder = c.Folder }).ToList();
        var panel = new StackPanel { Spacing = 8 };

        void Render()
        {
            panel.Children.Clear();
            panel.Children.Add(Ui.Grid("200,*,Auto,Auto,Auto", null, 8).Add(
                Ui.Text("名稱", 12, true, true).At(0), Ui.Text("資料夾（相對於 Mods；空白 = Mods 本身）", 12, true, true).At(1)));
            for (var i = 0; i < rows.Count; i++)
            {
                var c = rows[i];
                var idx = i;
                var nb = new TextBox { Text = c.Name };
                nb.TextChanged += (_, _) => c.Name = nb.Text;
                var fb = new TextBox { Text = c.Folder, PlaceholderText = "（Mods 資料夾本身）" };
                fb.TextChanged += (_, _) => c.Folder = fb.Text.Trim().Trim('\\', '/');
                var up = Ui.IconBtn(Glyph.Up, "上移", () =>
                {
                    if (idx == 0) return;
                    (rows[idx - 1], rows[idx]) = (rows[idx], rows[idx - 1]);
                    Render();
                });
                var down = Ui.IconBtn(Glyph.Down, "下移", () =>
                {
                    if (idx >= rows.Count - 1) return;
                    (rows[idx + 1], rows[idx]) = (rows[idx], rows[idx + 1]);
                    Render();
                });
                var del = Ui.IconBtn(Glyph.Delete, "移除分類（不會刪除資料夾）", () =>
                {
                    rows.RemoveAt(idx);
                    Render();
                });
                panel.Children.Add(Ui.Grid("200,*,Auto,Auto,Auto", null, 8).Add(nb.At(0), fb.At(1), up.At(2), down.At(3), del.At(4)));
            }
            panel.Children.Add(Ui.Btn("新增分類", Glyph.Add, () =>
            {
                rows.Add(new CategoryConfig { Id = "cat" + Guid.NewGuid().ToString("N")[..6], Name = "新分類", Folder = "NewCategory" });
                Render();
            }));
            panel.Children.Add(Ui.Text("第一個分類是預設分類：新角色、Others（未分類）都會放在這裡。", 12, false, true, true));
        }
        Render();
        panel.Width = 720;

        var r = await Dialogs.Show("分類管理", panel, "儲存", validate: () =>
        {
            if (rows.Count == 0) return "至少要有一個分類";
            if (rows.Any(c => string.IsNullOrWhiteSpace(c.Name))) return "分類名稱不能空白";
            if (rows.GroupBy(c => c.Folder.ToLowerInvariant()).Any(gr => gr.Count() > 1)) return "兩個分類不能使用同一個資料夾";
            return null;
        }, maxWidth: 820);
        if (r != ContentDialogResult.Primary) return;
        foreach (var c in rows.Where(c => c.Folder.Length > 0))
            Directory.CreateDirectory(Path.Combine(game.ModsRoot, c.Folder));
        game.Categories = rows;
        Settings.Save();
        await AppState.RefreshAsync();
        Notify.Success("已儲存分類");
    }
}
