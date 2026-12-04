using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;
using Windows.System;

namespace XXMISkinManager.UI.Pages;

public sealed record DetailArgs(string Key, string? SelectModKey = null);

public sealed class CharacterDetailPage : UserControl, IPage
{
    private static readonly (string Id, string Name)[] Columns =
    [
        ("enabled", "啟用"), ("", ""), ("name", "名稱"), ("folder", "資料夾"), ("author", "作者"),
        ("added", "加入日期"), ("presets", "預設組合"), ("note", "備註"),
    ];

    private string _key = "";
    private CharacterEntry? _ch;
    private List<ModEntry> _shownMods = new();
    private readonly Grid _header = new();
    private readonly TextBox _search = new() { PlaceholderText = "搜尋 mod…（Ctrl+F）", Width = 240 };
    private readonly ComboBox _view = Ui.Combo("", ["清單", "圖庫"], 0, 100);
    private readonly Slider _size = new() { Minimum = 160, Maximum = 420, Width = 140, StepFrequency = 10 };
    private readonly CheckBox _folderCol = Ui.Check("顯示資料夾欄", true);
    private readonly ComboBox _skin = new() { MinWidth = 160 };
    private readonly InfoBar _multiWarn = new() { Severity = InfoBarSeverity.Warning, IsClosable = false, Title = "同時啟用了多個 mod", Margin = new Thickness(20, 0, 20, 8) };
    private readonly ListView _list = new() { SelectionMode = ListViewSelectionMode.Extended, Padding = new Thickness(12, 0, 12, 12) };
    private readonly GridView _gallery = new() { SelectionMode = ListViewSelectionMode.Extended, Padding = new Thickness(20, 0, 20, 20) };
    private readonly Grid _colHeader;
    private readonly ModPane _pane = new();
    private bool _shown;
    private bool _filling;
    private Dictionary<Guid, List<string>> _presetMap = new();
    private HashSet<string> _noticeMods = new(StringComparer.OrdinalIgnoreCase);

    public CharacterDetailPage()
    {
        var addArc = Ui.Btn("新增壓縮檔", Glyph.Add, () => Ui.Safe(() => ModActions.AddArchives(Real())));
        var addDir = Ui.Btn("新增資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.AddFolder(Real())));
        var refresh = Ui.IconBtn(Glyph.Refresh, "從硬碟重新讀取（F5）", () => Ui.Safe(() => AppState.RefreshAsync(_key)));
        var more = new DropDownButton { Content = Ui.Row(6, Ui.Icon(Glyph.More), Ui.Text("選取的 mod")), Flyout = BulkMenu() };
        _size.Value = Settings.Game?.GalleryWidth ?? 240;

        var toolbar = Ui.Grid("Auto,*,Auto", null, 10);
        toolbar.Padding = new Thickness(20, 0, 20, 8);
        toolbar.Add(
            Ui.Row(10, _search, _view, _size, _folderCol).At(0),
            Ui.Row(8, more, addDir, addArc, refresh).At(2));

        _colHeader = Ui.Grid(null);
        _colHeader.Padding = new Thickness(24, 0, 24, 4);

        var left = Ui.Grid(null, "Auto,Auto,Auto,Auto,*");
        left.Add(_header.At(0, 0), toolbar.At(0, 1), _multiWarn.At(0, 2), _colHeader.At(0, 3), _list.At(0, 4), _gallery.At(0, 4));

        var paneScroll = new ScrollViewer { Content = _pane, Padding = new Thickness(0, 0, 12, 0) };
        var paneBorder = new Border
        {
            Child = paneScroll, Width = 400, Padding = new Thickness(16, 12, 4, 12),
            BorderBrush = Ui.Res("DividerStrokeColorDefaultBrush"), BorderThickness = new Thickness(1, 0, 0, 0),
        };
        var root = Ui.Grid("*,Auto");
        root.Add(left.At(0), paneBorder.At(1));
        Content = root;

        _search.TextChanged += (_, _) => RenderMods();
        _view.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            var g = Settings.Game;
            if (g != null)
            {
                g.DetailView = _view.SelectedIndex == 1 ? "gallery" : "list";
                Settings.Save();
            }
            RenderMods();
        };
        _size.ValueChanged += (_, _) =>
        {
            if (_filling) return;
            var g = Settings.Game;
            if (g != null) g.GalleryWidth = _size.Value;
            RenderMods();
        };
        _size.PointerCaptureLost += (_, _) => Settings.Save();
        _folderCol.Checked += (_, _) => SetFolderCol(true);
        _folderCol.Unchecked += (_, _) => SetFolderCol(false);
        _skin.SelectionChanged += (_, _) => { if (!_filling) RenderMods(); };
        _list.SelectionChanged += (_, _) => UpdatePane();
        _gallery.SelectionChanged += (_, _) => UpdatePane();
        _list.PreviewKeyDown += OnListKey;
        _gallery.PreviewKeyDown += OnListKey;

        DropHelper.Enable(root, "安裝到這個角色", p => ModActions.HandleDrop(p, Real()));

        AddKey(VirtualKey.F5, VirtualKeyModifiers.None, () => Ui.Safe(() => AppState.RefreshAsync(_key)));
        AddKey(VirtualKey.Escape, VirtualKeyModifiers.None, () => MainWindow.Current.Navigate("characters"));
        AddKey(VirtualKey.F, VirtualKeyModifiers.Control, () => _search.Focus(FocusState.Keyboard));
        AddKey(VirtualKey.S, VirtualKeyModifiers.Control, () => _pane.SaveIfAny());

        AppState.LibraryChanged += key =>
        {
            if (!_shown) return;
            if (key == null || Names.SameText(key, _key) || _ch?.IsLoose == true) Reload(null);
        };
        UpdateChecker.NoticesChanged += () => AppState.RunOnUi(() => { if (_shown) Reload(null); });
    }

    private void AddKey(VirtualKey k, VirtualKeyModifiers m, Action a)
    {
        var acc = new KeyboardAccelerator { Key = k, Modifiers = m };
        acc.Invoked += (_, e) =>
        {
            e.Handled = true;
            a();
        };
        KeyboardAccelerators.Add(acc);
    }

    private CharacterEntry? Real() => _ch is { IsLoose: false } ? _ch : null;

    public void OnShown(object? param)
    {
        _shown = true;
        string? select = null;
        if (param is DetailArgs a)
        {
            _key = a.Key;
            select = a.SelectModKey;
        }
        else if (param is string k) _key = k;
        var g = Settings.Game;
        _filling = true;
        _view.SelectedIndex = g?.DetailView == "gallery" ? 1 : 0;
        _folderCol.IsChecked = g?.ShowFolderColumn ?? true;
        _size.Value = g?.GalleryWidth ?? 240;
        _filling = false;
        _search.Text = "";
        Reload(select, true);
    }

    public void OnHidden() => _shown = false;

    private void SetFolderCol(bool on)
    {
        var g = Settings.Game;
        if (g != null && !_filling)
        {
            g.ShowFolderColumn = on;
            Settings.Save();
        }
        RenderMods();
    }

    private void Reload(string? selectModKey, bool resetSkin = false)
    {
        var lib = AppState.Lib;
        _ch = lib?.Find(_key);
        if (_ch == null)
        {
            if (_shown) MainWindow.Current.Navigate("characters");
            return;
        }
        var keep = selectModKey != null ? new HashSet<string> { selectModKey } : Selected().Select(m => m.Key).ToHashSet();
        _presetMap = AppState.Presets?.MembershipMap() ?? new();
        var g = Settings.Game;
        _noticeMods = g == null
            ? new(StringComparer.OrdinalIgnoreCase)
            : UpdateChecker.Load(g).Notices.Select(n => Library.Plain(n.ModPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        RenderHeader(resetSkin);
        RenderMods(keep);
    }

    private void RenderHeader(bool resetSkin)
    {
        var c = _ch!;
        _header.Children.Clear();
        _header.ColumnDefinitions.Clear();
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _header.ColumnSpacing = 18;
        _header.Padding = new Thickness(20, 8, 20, 12);

        var avatar = Images.Thumb(c.Avatar, c.IsLoose ? "?" : c.DisplayName, 96, 128, 200, 8, 40);
        if (!c.IsLoose)
        {
            var f = new MenuFlyout();
            f.Items.Add(Ui.MenuItem("貼上頭像", Glyph.Paste, () => Ui.Safe(() => ModActions.PasteAvatar(c))));
            f.Items.Add(Ui.MenuItem("選擇頭像…", Glyph.Picture, () => Ui.Safe(() => ModActions.PickAvatar(c))));
            avatar.ContextFlyout = f;
            ToolTipService.SetToolTip(avatar, "右鍵：更換頭像（也可以把圖片拖到頭像上）");
            DropHelper.Enable(avatar, "設為頭像", async p =>
            {
                if (p.Bitmap != null) await ModActions.SetAvatar(c, p.Bitmap, ".png");
                else if (p.Paths.FirstOrDefault(FileOps.IsImage) is { } img) await ModActions.SetAvatar(c, await File.ReadAllBytesAsync(img), Path.GetExtension(img));
            });
        }

        var info = Ui.Col(4, Ui.Title(c.DisplayName));
        info.Children.Add(Ui.Text(c.IsLoose ? "直接放在分類資料夾裡、還沒歸到角色的 mod。可以用「選取的 mod → 移動到其他角色」或角色總覽的「自動分類」整理。"
            : $"{c.Category.Name}　·　{c.Folder}" + (c.Meta.Rarity != null ? $"　·　{c.Meta.Rarity}★" : ""),
            13, false, true, true));
        var hg = Settings.Game;
        if (!c.IsLoose && hg != null && AppState.Lib is { } hl &&
            ElementService.Find(ElementService.All(hg, hl.Characters), c.Meta.Element) is { } def)
            info.Children.Insert(1, Ui.Row(6, ElementBadge.Make(hg, def, 22), Ui.Text(def.Name, 14)));
        info.Children.Add(Ui.Text($"共 {c.Mods.Count} 個 mod，{c.EnabledCount} 個啟用", 13));

        var opts = Ui.Row(12);
        if (!c.IsLoose)
        {
            var single = Ui.Check("單選模式", c.Meta.SingleSelect, v => Ui.Safe(async () =>
            {
                c.Meta.SingleSelect = v;
                await Task.Run(() => AppState.RequireLib.SaveMeta(c));
            }));
            single.Tip("開啟後，啟用一個 mod 時會自動停用同造型的其他 mod");
            opts.Children.Add(single);
        }
        _filling = true;
        var prevSkin = resetSkin ? 0 : _skin.SelectedIndex;
        _skin.Items.Clear();
        _skin.Items.Add("全部造型");
        _skin.Items.Add("預設造型");
        foreach (var s in c.Meta.Skins) _skin.Items.Add(s);
        _skin.SelectedIndex = prevSkin >= 0 && prevSkin < _skin.Items.Count ? prevSkin : 0;
        _filling = false;
        if (c.Meta.Skins.Count > 0) opts.Children.Add(Ui.Row(6, Ui.Text("造型", 13, false, true), _skin));
        info.Children.Add(opts);

        var buttons = Ui.Col(6,
            Ui.Btn("返回總覽", Glyph.Back, () => MainWindow.Current.Navigate("characters"), "Esc"),
            Ui.Btn("停用全部", Glyph.Power, () => Ui.Safe(() => AppState.Mutate(l => l.DisableAll(c), c.Key))),
            Ui.Btn("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(c.FullPath))));
        if (!c.IsLoose) buttons.Children.Add(Ui.Btn("編輯角色", Glyph.Edit, () => MainWindow.Current.Navigate("manager", c.Key)));
        var g = Settings.Game;
        if (g != null && Directory.Exists(g.ImporterRoot))
            buttons.Children.Add(Ui.Btn("開啟匯入器資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(g.ImporterRoot)), "3DMigoto / XXMI 模型匯入器資料夾"));
        foreach (var b in buttons.Children.OfType<Button>()) b.HorizontalAlignment = HorizontalAlignment.Stretch;

        _header.Add(avatar.At(0), info.At(1), buttons.At(2));
    }

    private string ColWidths() =>
        $"52,104,*,{(_folderCol.IsChecked == true ? "200" : "0")},130,104,140,180";

    private void RenderColHeader()
    {
        var g = Settings.Game;
        _colHeader.Children.Clear();
        _colHeader.ColumnDefinitions.Clear();
        foreach (var w in ColWidths().Split(',')) _colHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = Ui.Len(w) });
        _colHeader.ColumnSpacing = 10;
        for (var i = 0; i < Columns.Length; i++)
        {
            var (id, name) = Columns[i];
            if (id.Length == 0) continue;
            var arrow = g?.ModSort == id ? (g.ModSortDesc ? " ▼" : " ▲") : "";
            var b = new HyperlinkButton { Content = name + arrow, Padding = new Thickness(0), FontSize = 12 };
            b.Click += (_, _) =>
            {
                var gg = Settings.Game;
                if (gg == null) return;
                if (gg.ModSort == id) gg.ModSortDesc = !gg.ModSortDesc;
                else
                {
                    gg.ModSort = id;
                    gg.ModSortDesc = id is "added" or "enabled";
                }
                Settings.Save();
                RenderMods();
            };
            _colHeader.Add(b.At(i));
        }
    }

    private IEnumerable<ModEntry> Sorted(IEnumerable<ModEntry> mods)
    {
        var g = Settings.Game;
        var id = g?.ModSort ?? "name";
        var desc = g?.ModSortDesc == true;
        Func<ModEntry, IComparable> key = id switch
        {
            "enabled" => m => m.Enabled ? 1 : 0,
            "folder" => m => m.PlainName,
            "author" => m => m.Config.Author ?? "",
            "added" => m => m.Added,
            "presets" => m => _presetMap.TryGetValue(m.Config.Id, out var l) ? l.Count : 0,
            "note" => m => m.Config.Description ?? "",
            _ => m => m.DisplayName,
        };
        return desc
            ? mods.OrderByDescending(key).ThenBy(m => m.DisplayName, StringComparer.CurrentCulture)
            : mods.OrderBy(key).ThenBy(m => m.DisplayName, StringComparer.CurrentCulture);
    }

    private void RenderMods(HashSet<string>? keep = null)
    {
        var c = _ch;
        if (c == null) return;
        keep ??= Selected().Select(m => m.Key).ToHashSet();
        IEnumerable<ModEntry> q = c.Mods;
        if (_skin.SelectedIndex == 1) q = q.Where(m => m.Skin.Length == 0);
        else if (_skin.SelectedIndex > 1 && _skin.SelectedItem is string sk) q = q.Where(m => Names.SameText(m.Skin, sk));
        var s = _search.Text.Trim();
        if (s.Length > 0)
            q = q.Where(m => m.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             m.Folder.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             (m.Config.Author ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             (m.Config.Description ?? "").Contains(s, StringComparison.OrdinalIgnoreCase));
        _shownMods = Sorted(q).ToList();

        var multi = !c.IsLoose && !c.Meta.IsMultiMod && c.Mods.Where(m => m.Enabled).GroupBy(m => m.Skin.ToLowerInvariant()).Any(gr => gr.Count() > 1);
        _multiWarn.IsOpen = multi;
        _multiWarn.Message = "同一個造型啟用多個 mod 可能會互相衝突。若這個角色本來就可以同時用多個 mod，請在「角色管理」勾選「多 mod 角色」。";

        var gallery = _view.SelectedIndex == 1;
        _size.Visibility = gallery ? Visibility.Visible : Visibility.Collapsed;
        _folderCol.Visibility = gallery ? Visibility.Collapsed : Visibility.Visible;
        _list.Visibility = gallery ? Visibility.Collapsed : Visibility.Visible;
        _colHeader.Visibility = _list.Visibility;
        _gallery.Visibility = gallery ? Visibility.Visible : Visibility.Collapsed;

        var target = gallery ? (ListViewBase)_gallery : _list;
        _list.Items.Clear();
        _gallery.Items.Clear();
        if (!gallery) RenderColHeader();
        foreach (var m in _shownMods) target.Items.Add(gallery ? GalleryCard(m) : Row(m));
        foreach (var item in target.Items.OfType<FrameworkElement>())
            if (item.Tag is ModEntry m && keep.Contains(m.Key)) target.SelectedItems.Add(item);
        UpdatePane();
    }

    private Grid Row(ModEntry m)
    {
        var g = Ui.Grid(ColWidths(), null, 10);
        g.Tag = m;
        g.Padding = new Thickness(0, 6, 0, 6);
        g.Opacity = m.Enabled ? 1 : 0.55;

        var cb = new CheckBox { IsChecked = m.Enabled, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Center };
        cb.Click += (_, _) => Ui.Safe(() => ModActions.Toggle(m));
        ToolTipService.SetToolTip(cb, "開 / 關（選取後按空白鍵也可以）");

        var thumb = Images.Thumb(m.Image, m.DisplayName, 96, 54, 192, 4, 18);
        var nameCol = Ui.Col(2, Ui.Text(m.DisplayName, 14, true));
        var sub = new List<string>();
        if (m.Config.Version != null) sub.Add("v" + m.Config.Version);
        if (m.Skin.Length > 0) sub.Add("造型：" + m.Skin);
        if (_noticeMods.Contains(Library.Plain(m.FullPath))) sub.Add("⬆ 有更新");
        if (sub.Count > 0) nameCol.Children.Add(Ui.Text(string.Join("　·　", sub), 12, false, true));

        var presets = _presetMap.TryGetValue(m.Config.Id, out var pl) && m.Config.Id != Guid.Empty ? string.Join("、", pl) : "";
        g.Add(cb.At(0), thumb.At(1), nameCol.At(2),
            Ui.Text(m.Folder, 12, false, true).At(3),
            Ui.Text(m.Config.Author ?? "", 13).At(4),
            Ui.Text(m.Added.ToString("yyyy/MM/dd"), 13, false, true).At(5),
            Ui.Text(presets, 12, false, true).At(6),
            Ui.Text(m.Config.Description ?? "", 12, false, true).At(7));
        if (!string.IsNullOrEmpty(presets)) ToolTipService.SetToolTip(g.Children[^2], presets);
        if (m.Config.Description != null) ToolTipService.SetToolTip(g.Children[^1], m.Config.Description);
        g.ContextFlyout = ModActions.ModMenu(m, Selected);
        g.DoubleTapped += (_, e) =>
        {
            e.Handled = true;
            Ui.Safe(() => ModActions.Toggle(m));
        };
        return g;
    }

    private Grid GalleryCard(ModEntry m)
    {
        var w = _size.Value;
        var h = Math.Round(w * 0.6);
        var card = new Grid { Width = w, Tag = m, Opacity = m.Enabled ? 1 : 0.55 };
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h) });
        card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Add(Images.Thumb(m.Image, m.DisplayName, w, h, (int)(w * 2), 8, 40).At(0, 0));
        var cb = new CheckBox
        {
            IsChecked = m.Enabled, MinWidth = 0, Margin = new Thickness(8, 6, 0, 0),
            VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left,
        };
        cb.Click += (_, _) => Ui.Safe(() => ModActions.Toggle(m));
        var cbBack = new Border
        {
            Child = cb, Background = Ui.Res("SolidBackgroundFillColorBaseBrush"), CornerRadius = new CornerRadius(6),
            Margin = new Thickness(6), Padding = new Thickness(0, 0, 0, 4),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        card.Add(cbBack.At(0, 0));
        var lines = Ui.Col(0, Ui.Text(m.DisplayName, 14, true),
            Ui.Text($"{m.Config.Author ?? "—"}　·　{m.Added:yyyy/MM/dd}" + (_noticeMods.Contains(Library.Plain(m.FullPath)) ? "　·　⬆ 有更新" : ""), 12, false, true));
        lines.Margin = new Thickness(2, 6, 2, 4);
        card.Add(lines.At(0, 1));
        card.ContextFlyout = ModActions.ModMenu(m, Selected);
        card.DoubleTapped += (_, e) =>
        {
            e.Handled = true;
            Ui.Safe(() => ModActions.Toggle(m));
        };
        return card;
    }

    private IList<ModEntry> Selected()
    {
        var src = _view.SelectedIndex == 1 ? (ListViewBase)_gallery : _list;
        return src.SelectedItems.OfType<FrameworkElement>().Select(e => e.Tag).OfType<ModEntry>().ToList();
    }

    private void UpdatePane()
    {
        var sel = Selected();
        _pane.Show(sel.Count == 1 ? sel[0] : null, sel);
    }

    private void OnListKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Space)
        {
            e.Handled = true;
            var sel = Selected();
            if (sel.Count == 0) return;
            if (sel.Count == 1) Ui.Safe(() => ModActions.Toggle(sel[0]));
            else
            {
                var on = sel.Any(m => !m.Enabled);
                Ui.Safe(() => ModActions.SetEnabled(sel, on));
            }
        }
        else if (e.Key == VirtualKey.Delete)
        {
            e.Handled = true;
            var sel = Selected();
            if (sel.Count > 0) Ui.Safe(() => ModActions.Delete(sel));
        }
    }

    private MenuFlyout BulkMenu()
    {
        var f = new MenuFlyout();
        f.Items.Add(Ui.MenuItem("啟用", Glyph.Accept, () => Ui.Safe(() => ModActions.SetEnabled(Selected(), true))));
        f.Items.Add(Ui.MenuItem("停用", Glyph.Power, () => Ui.Safe(() => ModActions.SetEnabled(Selected(), false))));
        f.Items.Add(Ui.MenuItem("移動到其他角色…", Glyph.Move, () => Ui.Safe(() => ModActions.MoveDialog(Selected()))));
        f.Items.Add(Ui.MenuItem("指定造型…", Glyph.Person, () => Ui.Safe(async () =>
        {
            if (_ch == null || _ch.Meta.Skins.Count == 0) throw new UserError("這個角色沒有設定遊戲內造型，請到「角色管理」新增");
            await ModActions.SkinDialog(Selected(), _ch);
        })));
        f.Items.Add(Ui.MenuItem("刪除（移到垃圾桶）…", Glyph.Delete, () => Ui.Safe(() => ModActions.Delete(Selected()))));
        f.Items.Add(new MenuFlyoutSeparator());
        f.Items.Add(Ui.MenuItem("保存選取 mod 目前的按鍵狀態", Glyph.Save, () => Ui.Safe(async () =>
        {
            var sel = Selected();
            if (sel.Count == 0) throw new UserError("請先選取 mod");
            var n = await AppState.Mutate(_ => UserIni.SaveToMods(Settings.RequireGame, sel), _key, false);
            Notify.Success("已保存按鍵狀態", $"{n} 個 mod（只有啟用中的 mod 會被保存）");
        })));
        f.Items.Add(Ui.MenuItem("寫回選取 mod 保存的按鍵狀態", Glyph.Keyboard, () => Ui.Safe(async () =>
        {
            var sel = Selected();
            if (sel.Count == 0) throw new UserError("請先選取 mod");
            var n = await AppState.Mutate(_ => UserIni.ApplyFromMods(Settings.RequireGame, sel), _key);
            Notify.Success("已寫回 d3dx_user.ini", $"{n} 個 mod；需要 F10 才會生效");
        })));
        f.Items.Add(Ui.MenuItem("檢查選取 mod 的更新", Glyph.Update, () => Ui.Safe(() => ModActions.CheckUpdates(Selected()))));
        f.Items.Add(new MenuFlyoutSeparator());
        f.Items.Add(Ui.MenuItem("全選", Glyph.List, () =>
        {
            var src = _view.SelectedIndex == 1 ? (ListViewBase)_gallery : _list;
            src.SelectAll();
        }));
        return f;
    }
}
