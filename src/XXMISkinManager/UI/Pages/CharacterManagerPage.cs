using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class CharacterManagerPage : UserControl, IPage
{
    private readonly TextBox _search = new() { PlaceholderText = "搜尋角色…" };
    private readonly ListView _list = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly StackPanel _form = new() { Spacing = 12, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
    private List<CharacterEntry> _shownChars = new();
    private string? _selectedKey;
    private bool _shown;
    private bool _filling;

    public CharacterManagerPage()
    {
        var left = Ui.Grid(null, "Auto,Auto,Auto,*", 0, 10);
        left.Padding = new Thickness(20, 8, 12, 20);
        left.Width = 340;
        left.Add(
            Ui.Title("角色管理").At(0, 0),
            Ui.Col(6, Ui.Row(8, Ui.Btn("新增角色", Glyph.Add, () => Ui.Safe(Create), accent: true),
                    Ui.Btn("從 JASM 匯入", Glyph.Download, () => Ui.Safe(MiscDialogs.ImportJasmCharacters),
                        "匯入 JASM 的完整角色清單、名稱、頭像、屬性圖示（從 GitHub 下載）")), Ui.Row(8,
                Ui.Btn("分類管理", Glyph.Setting, () => Ui.Safe(CategoriesDialog.RunAsync)),
                Ui.Btn("屬性管理", Glyph.Setting, () => Ui.Safe(async () =>
                {
                    if (await ElementsDialog.RunAsync()) { RenderList(); RenderForm(); }
                }), "設定屬性名稱、圖示與順序"))).At(0, 1),
            _search.At(0, 2), _list.At(0, 3));
        var right = new ScrollViewer { Content = _form, Padding = new Thickness(20, 8, 24, 20) };
        var root = Ui.Grid("Auto,*");
        root.Add(left.At(0), right.At(1));
        Content = root;

        _search.TextChanged += (_, _) => RenderList();
        _list.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _shownChars.Count)
            {
                _selectedKey = _shownChars[_list.SelectedIndex].Key;
                RenderForm();
            }
        };
        AppState.LibraryChanged += _ => { if (_shown) { RenderList(); } };
    }

    public void OnShown(object? param)
    {
        _shown = true;
        if (param is string key) _selectedKey = key;
        RenderList();
        RenderForm();
    }

    public void OnHidden() => _shown = false;

    private void RenderList()
    {
        var lib = AppState.Lib;
        _filling = true;
        _list.Items.Clear();
        _shownChars.Clear();
        if (lib != null)
        {
            var q = _search.Text.Trim();
            var order = lib.Game.Categories.Select(c => c.Id).ToList();
            var elems = ElementService.All(lib.Game, lib.Characters);
            foreach (var c in lib.Characters.Where(c => !c.IsLoose)
                         .Where(c => q.Length == 0 || c.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     c.Folder.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     c.Meta.Keys.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase)))
                         .OrderBy(c => order.IndexOf(c.Category.Id)).ThenBy(c => c.DisplayName, StringComparer.CurrentCulture))
            {
                _shownChars.Add(c);
                var row = Ui.Row(10, Images.Thumb(c.Avatar, c.DisplayName, 36, 48, 96, 4, 16),
                    Ui.Col(0, Ui.Text(c.DisplayName + (c.Meta.IsDisabled ? "（隱藏）" : ""), 14, true),
                        Ui.Text($"{c.Category.Name}　·　{c.Mods.Count} 個 mod", 12, false, true)));
                if (ElementService.Find(elems, c.Meta.Element) is { } def) row.Children.Insert(1, ElementBadge.Make(lib.Game, def, 20));
                row.Opacity = c.Meta.IsDisabled ? 0.55 : 1;
                _list.Items.Add(row);
            }
            var idx = _shownChars.FindIndex(c => Names.SameText(c.Key, _selectedKey));
            _list.SelectedIndex = idx;
        }
        _filling = false;
    }

    private async Task Create()
    {
        var lib = AppState.RequireLib;
        var cats = lib.Game.Categories;
        var catBox = Ui.Combo("分類", cats.Select(c => c.Name), 0, 200);
        var folder = Ui.Box("資料夾名稱（必填，建議用英文，例如 Perlica）", "");
        var display = Ui.Box("顯示名稱", "", "例如：佩麗卡");
        var keys = Ui.Box("搜尋關鍵字 / 別名（用逗號分開）", "", "例如：perlica, 佩麗卡");
        var body = Ui.Col(10, catBox, folder, display, keys,
            Ui.Text("自動分類會用資料夾名稱、顯示名稱和別名比對 mod 名稱，別名越完整，分類越準確。", 12, false, true, true));
        body.Width = 480;
        if (await Dialogs.Show("新增角色", body, "建立", validate: () =>
            {
                if (string.IsNullOrWhiteSpace(folder.Text)) return "請輸入資料夾名稱";
                try { Names.Safe(folder.Text); }
                catch { return "資料夾名稱無效"; }
                return null;
            }) != ContentDialogResult.Primary) return;
        var meta = new CharacterMeta
        {
            DisplayName = string.IsNullOrWhiteSpace(display.Text) ? null : display.Text.Trim(),
            Keys = SplitKeys(keys.Text),
        };
        var cat = cats[Math.Max(0, catBox.SelectedIndex)];
        var folderName = folder.Text.Trim();
        var ch = await AppState.Mutate(l => l.CreateCharacter(cat, folderName, meta), null, false);
        _selectedKey = ch.Key;
        RenderList();
        RenderForm();
        Notify.Success("已建立角色", ch.DisplayName);
    }

    private static List<string> SplitKeys(string s) =>
        s.Split(new[] { ',', '，', '、', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private void RenderForm()
    {
        _form.Children.Clear();
        var lib = AppState.Lib;
        var c = _selectedKey == null ? null : lib?.Find(_selectedKey);
        if (lib == null || c == null || c.IsLoose)
        {
            _form.Children.Add(Ui.Text("選擇左邊的角色來編輯，或按「新增角色」。\n\n" +
                                       "因為這個管理器不限遊戲，角色資料（名稱、別名、頭像、屬性…）都存在角色資料夾裡的 .xsm_character.json，" +
                                       "可以從 JASM 匯入，也可以自己建立。", 14, false, true, true));
            return;
        }
        var meta = c.Meta;
        var game = lib.Game;

        var avatar = Images.Thumb(c.Avatar, c.DisplayName, 120, 160, 240, 8, 48);
        DropHelper.Enable(avatar, "設為頭像", async p =>
        {
            if (p.Bitmap != null) await ModActions.SetAvatar(c, p.Bitmap, ".png");
            else if (p.Paths.FirstOrDefault(FileOps.IsImage) is { } img) await ModActions.SetAvatar(c, await File.ReadAllBytesAsync(img), Path.GetExtension(img));
            RenderForm();
        });
        var avatarBtns = Ui.Col(6,
            Ui.Btn("選擇圖片…", Glyph.Picture, () => Ui.Safe(async () => { await ModActions.PickAvatar(c); RenderForm(); })),
            Ui.Btn("貼上圖片", Glyph.Paste, () => Ui.Safe(async () => { await ModActions.PasteAvatar(c); RenderForm(); })),
            Ui.Btn("清除圖片", Glyph.Clear, () => Ui.Safe(async () =>
            {
                await AppState.Mutate(_ => Library.ClearImage(c.FullPath, CharacterMeta.AvatarName), c.Key, false);
                RenderForm();
            })));
        var head = Ui.Row(16, avatar, Ui.Col(6, Ui.Title(c.DisplayName),
            Ui.Text($"{c.Category.Name}　·　{c.FullPath}", 12, false, true, true),
            Ui.Text($"{c.Mods.Count} 個 mod（{c.EnabledCount} 個啟用）", 13), avatarBtns));
        _form.Children.Add(head);

        var display = Ui.Box("顯示名稱", meta.DisplayName ?? "", c.Folder);
        var folder = Ui.Box("資料夾名稱", c.Folder);
        var catBox = Ui.Combo("分類", game.Categories.Select(x => x.Name), Math.Max(0, game.Categories.FindIndex(x => x.Id == c.Category.Id)), 200);
        var keys = Ui.Box("搜尋關鍵字 / 別名（用逗號分開）", string.Join(", ", meta.Keys), "", true);
        var element = new ComboBox { Header = "屬性 / 元素（選填）", IsEditable = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var e in ElementService.All(game, lib.Characters)) element.Items.Add(e.Name);
        element.Text = meta.Element ?? "";
        var rarity = new NumberBox { Header = "稀有度（選填）", Value = meta.Rarity ?? double.NaN, Minimum = 0, Maximum = 10, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var release = Ui.Box("上線日期（選填，例如 2026-01-22）", meta.ReleaseDateValue?.ToString("yyyy-MM-dd") ?? "");
        var skins = Ui.Box("遊戲內造型（用逗號分開；mod 可以指定屬於哪個造型）", string.Join(", ", meta.Skins), "", true);
        var multi = Ui.Check("多 mod 角色（可以同時啟用多個 mod，不顯示衝突提醒）", meta.IsMultiMod);
        var single = Ui.Check("單選模式（啟用一個 mod 時自動停用同造型的其他 mod）", meta.SingleSelect);
        var hidden = Ui.Check("隱藏這個角色（在角色總覽中不顯示）", meta.IsDisabled);

        _form.Children.Add(Ui.Grid("*,*", null, 12).Add(display.At(0), folder.At(1)));
        _form.Children.Add(Ui.Grid("*,*,*", null, 12).Add(catBox.At(0), element.At(1), rarity.At(2)));
        _form.Children.Add(release);
        _form.Children.Add(keys);
        _form.Children.Add(skins);
        _form.Children.Add(multi);
        _form.Children.Add(single);
        _form.Children.Add(hidden);

        var save = Ui.Btn("儲存變更", Glyph.Save, () => Ui.Safe(async () =>
        {
            meta.DisplayName = string.IsNullOrWhiteSpace(display.Text) ? null : display.Text.Trim();
            meta.Keys = SplitKeys(keys.Text);
            var elText = element.SelectedItem as string ?? element.Text;
            meta.Element = string.IsNullOrWhiteSpace(elText) ? null : elText.Trim();
            meta.Rarity = double.IsNaN(rarity.Value) ? null : (int)rarity.Value;
            meta.ReleaseDate = DateTime.TryParse(release.Text, out var d) ? d.ToString("yyyy-MM-ddT00:00:00") : null;
            meta.Skins = SplitKeys(skins.Text);
            meta.IsMultiMod = multi.IsChecked == true;
            meta.SingleSelect = single.IsChecked == true;
            meta.IsDisabled = hidden.IsChecked == true;
            var newFolder = folder.Text.Trim();
            var newCat = game.Categories[Math.Max(0, catBox.SelectedIndex)];
            var moving = newFolder != c.Folder || newCat.Id != c.Category.Id;
            await AppState.Mutate(l =>
            {
                l.SaveMeta(c);
                if (moving) l.RenameCharacter(c, newFolder, newCat);
            }, moving ? null : c.Key, moving);
            _selectedKey = newCat.Id + "/" + Names.Safe(newFolder);
            RenderList();
            RenderForm();
            Notify.Success("已儲存角色", meta.DisplayName ?? newFolder);
        }), accent: true);
        var undo = Ui.Btn("還原變更", Glyph.Cancel, RenderForm);
        var reset = Ui.Btn("重設角色資料…", Glyph.Clear, () => Ui.Safe(async () =>
        {
            if (!await Dialogs.Confirm("重設角色資料", "會刪除顯示名稱、別名、造型等資料（.xsm_character.json），資料夾和 mod 不受影響。", "重設")) return;
            await AppState.Mutate(_ =>
            {
                var p = Path.Combine(c.FullPath, CharacterMeta.FileName);
                if (File.Exists(p)) File.Delete(p);
            }, c.Key, false);
            RenderForm();
        }));
        var del = Ui.Btn("刪除角色…", Glyph.Delete, () => Ui.Safe(async () =>
        {
            var msg = c.Mods.Count > 0
                ? $"「{c.DisplayName}」裡還有 {c.Mods.Count} 個 mod，整個資料夾（包含 mod）會移到垃圾桶。確定嗎？"
                : $"要把「{c.DisplayName}」的資料夾移到垃圾桶嗎？";
            if (!await Dialogs.Confirm("刪除角色", msg, "移到垃圾桶")) return;
            await AppState.Mutate(l => l.DeleteCharacter(c), null, c.EnabledCount > 0);
            _selectedKey = null;
            RenderList();
            RenderForm();
        }));
        var open = Ui.Btn("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(c.FullPath)));
        var go = Ui.Btn("前往角色頁", Glyph.OpenWeb, () => MainWindow.Current.Navigate("detail", c.Key));
        _form.Children.Add(Ui.Row(8, save, undo, open, go));
        _form.Children.Add(Ui.Row(8, reset, del));
    }
}
