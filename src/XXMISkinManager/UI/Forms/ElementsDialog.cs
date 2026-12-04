using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Forms;

public static class ElementsDialog
{
    private sealed class Row
    {
        public string? Original;
        public string Name = "";
        public string? Icon;
        public string? Color;
    }

    private static readonly string[] JasmGames = ["Genshin", "Honkai", "WuWa", "ZZZ"];

    public static async Task<bool> RunAsync()
    {
        var g = Settings.RequireGame;
        var lib = AppState.RequireLib;
        var rows = new List<Row>();
        var deleted = new List<string>();

        void LoadRows()
        {
            rows.Clear();
            foreach (var e in ElementService.All(g, lib.Characters))
                rows.Add(new Row { Original = e.Name, Name = e.Name, Icon = e.Icon, Color = e.Color });
        }

        ElementStore ToStore() => new()
        {
            Elements = rows.Where(r => !string.IsNullOrWhiteSpace(r.Name))
                .Select(r => new ElementDef { Name = r.Name.Trim(), Icon = r.Icon, Color = r.Color }).ToList(),
        };

        LoadRows();
        var panel = new StackPanel { Spacing = 8 };

        void Render()
        {
            panel.Children.Clear();
            panel.Children.Add(Ui.Text("屬性的名稱要和角色資料裡的「屬性」相同。改名時，使用這個屬性的角色會一起更新。\n沒有設定圖示的屬性會顯示彩色圓形。", 13, false, true, true));
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var idx = i;
                var badge = ElementBadge.Make(g, new ElementDef { Name = r.Name, Icon = r.Icon, Color = r.Color }, 36, false);
                var name = new TextBox { Text = r.Name, PlaceholderText = "屬性名稱", VerticalAlignment = VerticalAlignment.Center };
                name.TextChanged += (_, _) => r.Name = name.Text;
                var count = r.Original == null ? 0 : lib.Characters.Count(c => Names.SameText(c.Meta.Element?.Trim(), r.Original));
                var countText = Ui.Text($"{count} 個角色", 12, false, true);
                countText.Width = 70;

                async Task SetIcon(byte[] data, string ext)
                {
                    var nm = string.IsNullOrWhiteSpace(r.Name) ? "element" + idx : r.Name;
                    r.Icon = await Task.Run(() => ElementService.SaveIcon(g, nm, data, ext));
                    Images.Invalidate(Path.Combine(ElementService.Dir(g), r.Icon));
                    Render();
                }

                var btns = Ui.Row(4,
                    Ui.IconBtn(Glyph.Picture, "選擇圖示（png / svg / webp…）", () => Ui.Safe(async () =>
                    {
                        var f = Picker.File("選擇屬性圖示", Picker.Images);
                        if (f != null) await SetIcon(await File.ReadAllBytesAsync(f), Path.GetExtension(f));
                    })),
                    Ui.IconBtn(Glyph.Paste, "貼上剪貼簿的圖片", () => Ui.Safe(async () =>
                    {
                        var img = await ClipboardHelper.GetImage() ?? throw new UserError("剪貼簿裡沒有圖片");
                        await SetIcon(img.Data, img.Ext);
                    })),
                    Ui.IconBtn(Glyph.Clear, "清除圖示（改用彩色圓形）", () =>
                    {
                        r.Icon = null;
                        Render();
                    }),
                    Ui.IconBtn(Glyph.Up, "上移", () =>
                    {
                        if (idx == 0) return;
                        (rows[idx - 1], rows[idx]) = (rows[idx], rows[idx - 1]);
                        Render();
                    }),
                    Ui.IconBtn(Glyph.Down, "下移", () =>
                    {
                        if (idx >= rows.Count - 1) return;
                        (rows[idx + 1], rows[idx]) = (rows[idx], rows[idx + 1]);
                        Render();
                    }),
                    Ui.IconBtn(Glyph.Delete, "刪除屬性（使用它的角色會變成未設定屬性）", () =>
                    {
                        if (r.Original != null) deleted.Add(r.Original);
                        rows.RemoveAt(idx);
                        Render();
                    }));
                var line = Ui.Grid("Auto,*,Auto,Auto", null, 10);
                line.Add(badge.At(0), name.At(1), countText.At(2), btns.At(3));
                panel.Children.Add(line);
            }
            panel.Children.Add(Ui.Btn("新增屬性", Glyph.Add, () =>
            {
                rows.Add(new Row { Name = "" });
                Render();
            }));

            panel.Children.Add(Ui.Divider());
            panel.Children.Add(Ui.Text("從 JASM 匯入屬性與圖示（原神 / 星穹鐵道 / 鳴潮 / 絕區零）", 14, true));
            var jasmDir = Ui.Box("JASM 程式資料夾（選填，留空會從 JASM 的 GitHub 下載）", "");
            var browse = Ui.Btn("瀏覽…", Glyph.Folder, () =>
            {
                var d = Picker.Folder("選擇 JASM 程式資料夾");
                if (d != null) jasmDir.Text = d;
            });
            browse.VerticalAlignment = VerticalAlignment.Bottom;
            var gameBox = Ui.Combo("遊戲", JasmGames.Select(x => JasmImport.GameName(x)), GuessJasmGame(g), 180);
            var langBox = Ui.Combo("名稱語言", ["英文（Pyro…）", "簡體中文（JASM 只提供簡體）"], 0, 220);
            var overwrite = Ui.Check("覆蓋已經設定的圖示", false);
            var import = Ui.Btn("匯入", Glyph.Import, () => Ui.Safe(async () =>
            {
                var key = JasmGames[Math.Max(0, gameBox.SelectedIndex)];
                var local = jasmDir.Text.Trim().Trim('"');
                string assets;
                if (local.Length > 0)
                    assets = JasmImport.AssetsDir(local, key) ?? throw new UserError("在這個資料夾裡找不到 Assets\\Games\\" + key);
                else
                    assets = await MainWindow.Current.RunBusy("從 GitHub 下載 JASM 屬性圖示…", () => JasmImport.DownloadAssets(key, null));
                var lang = langBox.SelectedIndex == 1 ? "zh-cn" : "en";
                var ow = overwrite.IsChecked == true;
                ElementService.Save(g, ToStore());
                var n = await Task.Run(() => ElementService.ImportFromJasm(g, assets, lang, ow));
                LoadRows();
                Render();
                Notify.Success("已匯入屬性", $"{n} 個屬性");
            }));
            import.VerticalAlignment = VerticalAlignment.Bottom;
            panel.Children.Add(Ui.Grid("*,Auto", null, 8).Add(jasmDir.At(0), browse.At(1)));
            panel.Children.Add(Ui.Row(10, gameBox, langBox, import));
            panel.Children.Add(overwrite);
            panel.Children.Add(Ui.Text("提示：角色資料裡的屬性名稱要和這裡一致。如果角色是用英文匯入（Pyro），屬性也請用英文匯入。", 12, false, true, true));
        }

        Render();
        panel.Width = 760;
        var res = await Dialogs.Show("屬性管理", panel, "儲存", validate: () =>
        {
            var names = rows.Where(r => !string.IsNullOrWhiteSpace(r.Name)).Select(r => r.Name.Trim().ToLowerInvariant()).ToList();
            return names.Count != names.Distinct().Count() ? "有兩個屬性的名稱相同" : null;
        }, maxWidth: 880);
        if (res != ContentDialogResult.Primary) return false;

        var store = ToStore();
        var renames = rows.Where(r => r.Original != null && !string.IsNullOrWhiteSpace(r.Name) && r.Name.Trim() != r.Original)
            .Select(r => (r.Original!, r.Name.Trim())).ToList();
        var clears = deleted.ToList();
        await AppState.Mutate(l =>
        {
            ElementService.Save(g, store);
            foreach (var (o, n) in renames) ElementService.RenameInCharacters(l, o, n);
            foreach (var o in clears) ElementService.RenameInCharacters(l, o, null);
        }, null, false);
        Notify.Success("已儲存屬性", $"{store.Elements.Count} 個屬性");
        return true;
    }

    private static int GuessJasmGame(GameConfig g) => g.XxmiImporter.ToUpperInvariant() switch
    {
        "SRMI" => 1,
        "WWMI" => 2,
        "ZZMI" => 3,
        _ => 0,
    };
}
