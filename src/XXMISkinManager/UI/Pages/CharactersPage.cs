using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;
using Windows.System;

namespace XXMISkinManager.UI.Pages;

public sealed class CharactersPage : UserControl, IPage
{
    private static readonly (string Id, string Name)[] Sorts =
    [
        ("name", "名稱"), ("count", "mod 數量"), ("recent", "最近新增 mod"),
        ("release", "上線日期"), ("rarity", "稀有度"),
    ];

    private readonly TextBox _search = new() { PlaceholderText = "搜尋角色、別名…（Ctrl+F）", Width = 260 };
    private readonly ComboBox _cat = new() { MinWidth = 140 };
    private readonly ComboBox _sort = new() { MinWidth = 140 };
    private readonly ToggleButton _desc = new() { Content = Ui.Icon(Glyph.Sort) };
    private readonly StackPanel _elementBar = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly HashSet<string> _selectedElements = new(StringComparer.OrdinalIgnoreCase);
    private List<ElementDef> _elems = new();
    private List<string> _sortIds = new();
    private readonly ComboBox _preset = new() { MinWidth = 160, PlaceholderText = "選擇預設組合" };
    private readonly CheckBox _hasMods = Ui.Check("有 mod", false);
    private readonly CheckBox _hasEnabled = Ui.Check("有啟用", false);
    private readonly CheckBox _hasUpdates = Ui.Check("有更新", false);
    private readonly CheckBox _showHidden = Ui.Check("顯示隱藏的角色", false);
    private static readonly (string Id, string Name)[] Groups =
    [
        ("none", "不分組"), ("element", "依屬性分組"), ("category", "依分類分組"), ("rarity", "依稀有度分組"),
    ];

    private readonly ComboBox _groupBy = new() { MinWidth = 140 };
    private readonly StackPanel _groups = new() { Spacing = 4, Padding = new Thickness(20, 0, 20, 20) };
    private readonly ScrollViewer _scroll = new();
    private readonly HashSet<string> _collapsed = new();
    private readonly TextBlock _count = Ui.Text("", 13, false, true);
    private readonly Grid _empty = new() { Visibility = Visibility.Collapsed };
    private bool _shown;
    private bool _filling;

    public CharactersPage()
    {
        _desc.Tip("反向排序");
        _sort.Header = null;
        foreach (var gr in Groups) _groupBy.Items.Add(gr.Name);
        _groupBy.Tip("像 JASM 一樣依角色屬性（元素）分區顯示");
        _scroll.Content = _groups;

        var addArc = Ui.Btn("新增壓縮檔", Glyph.Add, () => Ui.Safe(() => ModActions.AddArchives(null)), "安裝 zip / rar / 7z，會自動判斷角色");
        var addDir = Ui.Btn("新增資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.AddFolder(null)));
        var sort = Ui.Btn("自動分類", Glyph.Lightning, () => Ui.Safe(AutoSort), "把未分類（以及 Others 裡）的 mod 依名稱歸到對應角色");
        var rnd = Ui.Btn("隨機", Glyph.Shuffle, () => Ui.Safe(MiscDialogs.Randomize), "隨機切換 mod");
        var apply = Ui.Btn("套用", Glyph.Accept, () => Ui.Safe(ApplyPreset));
        var refresh = Ui.IconBtn(Glyph.Refresh, "重新讀取（F5）", () => Ui.Safe(() => AppState.RefreshAsync()));

        var head = Ui.Grid("Auto,*,Auto", null, 12);
        head.Padding = new Thickness(20, 4, 20, 8);
        head.Add(
            Ui.Col(2, Ui.Title("角色總覽"), _count).At(0),
            Ui.Row(8, Ui.Text("預設組合", 13, false, true), _preset, apply, rnd, sort, addDir, addArc, refresh).At(2));

        var filters = Ui.Row(10, _search, _cat, _groupBy, Ui.Text("排序", 13, false, true), _sort, _desc, _hasMods, _hasEnabled, _hasUpdates, _showHidden);
        filters.Margin = new Thickness(20, 0, 20, 8);
        var filterScroll = new ScrollViewer
        {
            Content = filters, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Auto,
        };

        _elementBar.Margin = new Thickness(20, 0, 20, 8);
        var elementScroll = new ScrollViewer
        {
            Content = _elementBar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Auto,
        };

        var dropHint = DropHelper.Zone("把 mod 壓縮檔、資料夾或 GameBanana 網址拖到這個頁面，會自動判斷角色並開啟安裝視窗");
        dropHint.Margin = new Thickness(20, 0, 20, 10);

        _empty.Children.Add(Ui.Col(12,
            Ui.Text("這個遊戲還沒有任何角色資料夾", 18, true),
            Ui.Text("可以到「角色管理」新增角色，或直接拖入 mod 讓程式建立。", 14, false, true),
            Ui.Btn("前往角色管理", Glyph.Person, () => MainWindow.Current.Navigate("manager"))).Margin(40, 20, 40, 20));

        var root = Ui.Grid(null, "Auto,Auto,Auto,Auto,*");
        root.Add(head.At(0, 0), filterScroll.At(0, 1), elementScroll.At(0, 2), dropHint.At(0, 3), _scroll.At(0, 4), _empty.At(0, 4));
        Content = root;

        _groupBy.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            var g = Settings.Game;
            if (g != null && _groupBy.SelectedIndex >= 0)
            {
                g.GroupBy = Groups[_groupBy.SelectedIndex].Id;
                Settings.Save();
            }
            Render();
        };
        _search.TextChanged += (_, _) => Render();
        _cat.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            var g = Settings.Game;
            if (g != null)
            {
                g.CategoryFilter = _cat.SelectedIndex <= 0 ? null : g.Categories[_cat.SelectedIndex - 1].Id;
                Settings.Save();
            }
            Render();
        };
        _sort.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            var g = Settings.Game;
            if (g != null && _sort.SelectedIndex >= 0 && _sort.SelectedIndex < _sortIds.Count)
            {
                g.Sort = _sortIds[_sort.SelectedIndex];
                Settings.Save();
            }
            Render();
        };
        _desc.Click += (_, _) =>
        {
            var g = Settings.Game;
            if (g != null)
            {
                g.SortDesc = _desc.IsChecked == true;
                Settings.Save();
            }
            Render();
        };
        foreach (var c in new[] { _hasMods, _hasEnabled, _hasUpdates, _showHidden })
        {
            c.Checked += (_, _) => Render();
            c.Unchecked += (_, _) => Render();
        }

        DropHelper.Enable(root, "安裝 mod（自動判斷角色）", p => ModActions.HandleDrop(p, null));

        var find = new KeyboardAccelerator { Key = VirtualKey.F, Modifiers = VirtualKeyModifiers.Control };
        find.Invoked += (_, a) => { a.Handled = true; _search.Focus(FocusState.Keyboard); };
        var f5 = new KeyboardAccelerator { Key = VirtualKey.F5 };
        f5.Invoked += (_, a) => { a.Handled = true; Ui.Safe(() => AppState.RefreshAsync()); };
        KeyboardAccelerators.Add(find);
        KeyboardAccelerators.Add(f5);

        AppState.LibraryChanged += _ => { if (_shown) Render(); };
        UpdateChecker.NoticesChanged += () => AppState.RunOnUi(() => { if (_shown) Render(); });
    }

    public void OnShown(object? param)
    {
        _shown = true;
        var g = Settings.Game;
        _sortIds = new();
        _filling = true;
        _cat.Items.Clear();
        _cat.Items.Add("全部分類");
        if (g != null) foreach (var c in g.Categories) _cat.Items.Add(c.Name);
        _cat.SelectedIndex = g?.CategoryFilter == null ? 0 : Math.Max(0, g.Categories.FindIndex(c => c.Id == g.CategoryFilter) + 1);
        _groupBy.SelectedIndex = Math.Max(0, Array.FindIndex(Groups, x => x.Id == g?.GroupBy));
        _desc.IsChecked = g?.SortDesc == true;
        _filling = false;
        FillPresets();
        Render();
    }

    public void OnHidden() => _shown = false;

    private void FillPresets()
    {
        var sel = _preset.SelectedItem as string;
        _preset.Items.Clear();
        var ps = AppState.Presets;
        if (ps == null) return;
        foreach (var p in ps.List()) _preset.Items.Add(p.Name);
        if (sel != null && _preset.Items.Contains(sel)) _preset.SelectedItem = sel;
    }

    private async Task ApplyPreset()
    {
        if (_preset.SelectedItem is not string name) throw new UserError("請先選擇預設組合");
        await PresetsPage.ApplyAsync(name);
    }

    private async Task AutoSort()
    {
        var lib = AppState.RequireLib;
        if (!await Dialogs.Confirm("自動分類",
                $"會把「未分類」以及「{lib.Game.OthersFolder}」裡的 mod，依名稱與角色別名移到對應的角色資料夾。\n判斷不出來的會放到「{lib.Game.OthersFolder}」。", "開始分類")) return;
        var (moved, left) = await MainWindow.Current.RunBusy("自動分類中…", () => AppState.Mutate(l => l.AutoSort(), null, false));
        Notify.Success("自動分類完成", $"移動了 {moved} 個 mod；{left} 個無法判斷（在 {lib.Game.OthersFolder}）");
    }

    private void FillSorts(List<CharacterEntry> chars, GameConfig g)
    {
        var ids = new List<string> { "name", "count", "recent" };
        if (chars.Select(c => c.Meta.ReleaseDateValue).Where(d => d != null).Distinct().Count() > 1) ids.Add("release");
        if (chars.Any(c => c.Meta.Rarity != null)) ids.Add("rarity");
        if (ids.SequenceEqual(_sortIds) && _sort.SelectedIndex >= 0) return;
        _filling = true;
        _sortIds = ids;
        _sort.Items.Clear();
        foreach (var id in ids) _sort.Items.Add(Sorts.First(x => x.Id == id).Name);
        _sort.SelectedIndex = Math.Max(0, ids.IndexOf(g.Sort));
        _filling = false;
    }

    private void FillElementBar(GameConfig g)
    {
        _elementBar.Children.Clear();
        _selectedElements.RemoveWhere(n => !_elems.Any(e => Names.SameText(e.Name, n)));
        _elementBar.Children.Add(Ui.Text("屬性", 13, false, true));
        if (_elems.Count == 0)
            _elementBar.Children.Add(Ui.Text("還沒有設定屬性（可以從 JASM 匯入，或在角色管理填寫）", 12, false, true));
        foreach (var e in _elems)
        {
            var name = e.Name;
            var count = AppState.Lib?.Characters.Count(c => !c.IsLoose && Names.SameText(c.Meta.Element?.Trim(), name)) ?? 0;
            var tb = new ToggleButton
            {
                Content = ElementBadge.Make(g, e, 26, false),
                IsChecked = _selectedElements.Contains(name),
                Padding = new Thickness(6, 4, 6, 4),
                MinWidth = 0,
            };
            ToolTipService.SetToolTip(tb, $"{name}（{count} 個角色）");
            tb.Click += (_, _) =>
            {
                if (tb.IsChecked == true) _selectedElements.Add(name);
                else _selectedElements.Remove(name);
                Render();
            };
            _elementBar.Children.Add(tb);
        }
        if (_selectedElements.Count > 0)
            _elementBar.Children.Add(Ui.Btn("清除", Glyph.Clear, () =>
            {
                _selectedElements.Clear();
                Render();
            }, "顯示全部屬性"));
        _elementBar.Children.Add(Ui.IconBtn(Glyph.Setting, "屬性管理：名稱、圖示、順序（也可以從 JASM 匯入圖示）",
            () => Ui.Safe(async () => { if (await ElementsDialog.RunAsync()) Render(); })));
    }

    private void Render()
    {
        var lib = AppState.Lib;
        var g = Settings.Game;
        _groups.Children.Clear();
        if (lib == null || g == null)
        {
            _count.Text = "尚未設定遊戲";
            return;
        }
        var all = lib.Characters;
        _elems = ElementService.All(g, all);
        FillSorts(all, g);
        FillElementBar(g);
        var notices = UpdateChecker.Load(g).Notices;
        var withNotice = notices.Select(n => n.CharacterKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        IEnumerable<CharacterEntry> q = all;
        if (_cat.SelectedIndex > 0 && _cat.SelectedIndex - 1 < g.Categories.Count)
        {
            var catId = g.Categories[_cat.SelectedIndex - 1].Id;
            q = q.Where(c => c.Category.Id == catId);
        }
        if (_showHidden.IsChecked != true) q = q.Where(c => !c.Meta.IsDisabled);
        if (_hasMods.IsChecked == true) q = q.Where(c => c.Mods.Count > 0);
        if (_hasEnabled.IsChecked == true) q = q.Where(c => c.EnabledCount > 0);
        if (_hasUpdates.IsChecked == true) q = q.Where(c => withNotice.Contains(c.Key));
        if (_selectedElements.Count > 0) q = q.Where(c => c.Meta.Element != null && _selectedElements.Contains(c.Meta.Element.Trim()));
        var s = _search.Text.Trim();
        if (s.Length > 0)
        {
            q = q.Where(c => c.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             c.Folder.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             c.Meta.Keys.Any(k => k.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                             c.Meta.Skins.Any(k => k.Contains(s, StringComparison.OrdinalIgnoreCase)));
        }

        var sortId = _sort.SelectedIndex >= 0 && _sort.SelectedIndex < _sortIds.Count ? _sortIds[_sort.SelectedIndex] : "name";
        var list = Sort(q.ToList(), sortId, _desc.IsChecked == true, g);

        RenderGroups(list, g, withNotice);

        var mods = all.Sum(c => c.Mods.Count);
        var on = all.Sum(c => c.EnabledCount);
        _count.Text = $"顯示 {list.Count} / {all.Count(c => !c.IsLoose)} 個角色　·　{mods} 個 mod（{on} 個啟用）";
        _empty.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static List<CharacterEntry> Sort(List<CharacterEntry> list, string sortId, bool invert, GameConfig g)
    {
        var byName = StringComparer.CurrentCulture;
        IOrderedEnumerable<CharacterEntry> sorted = sortId switch
        {
            "count" => invert ? list.OrderBy(c => c.Mods.Count) : list.OrderByDescending(c => c.Mods.Count),
            "recent" => invert
                ? list.OrderBy(c => c.Mods.Count == 0 ? DateTime.MaxValue : c.Mods.Min(m => m.Added))
                : list.OrderByDescending(c => c.Mods.Count == 0 ? DateTime.MinValue : c.Mods.Max(m => m.Added)),
            "release" => invert
                ? list.OrderBy(c => c.Meta.ReleaseDateValue ?? DateTime.MaxValue)
                : list.OrderByDescending(c => c.Meta.ReleaseDateValue ?? DateTime.MinValue),
            "rarity" => invert
                ? list.OrderBy(c => c.Meta.Rarity ?? int.MaxValue)
                : list.OrderByDescending(c => c.Meta.Rarity ?? int.MinValue),
            _ => invert ? list.OrderByDescending(c => c.DisplayName, byName) : list.OrderBy(c => c.DisplayName, byName),
        };
        if (sortId != "name") sorted = sorted.ThenBy(c => c.DisplayName, byName);
        var others = g.OthersFolder;
        return sorted
            .OrderBy(c => c.IsLoose ? 0
                : Names.SameText(c.Folder, others) ? 1
                : g.Pinned.Contains(c.Key, StringComparer.OrdinalIgnoreCase) ? 2
                : 3)
            .ToList();
    }

    private void RenderGroups(List<CharacterEntry> list, GameConfig g, HashSet<string> withNotice)
    {
        var mode = _groupBy.SelectedIndex >= 0 ? Groups[_groupBy.SelectedIndex].Id : "none";
        if (mode == "none")
        {
            _groups.Children.Add(Section(null, "all", list, g, withNotice));
            return;
        }

        var loose = list.Where(c => c.IsLoose).ToList();
        var pinned = list.Where(c => !c.IsLoose && g.Pinned.Contains(c.Key, StringComparer.OrdinalIgnoreCase)).ToList();
        var rest = list.Where(c => !c.IsLoose && !pinned.Contains(c)).ToList();
        if (loose.Count > 0) _groups.Children.Add(Section("待整理", "#loose", loose, g, withNotice));
        if (pinned.Count > 0) _groups.Children.Add(Section("釘選", "#pinned", pinned, g, withNotice));

        const string none = "\uFFFF";
        IEnumerable<IGrouping<string, CharacterEntry>> groups = mode switch
        {
            "category" => rest.GroupBy(c => c.Category.Id)
                .OrderBy(gr => g.Categories.FindIndex(x => x.Id == gr.Key)),
            "rarity" => rest.GroupBy(c => c.Meta.Rarity is { } r ? r.ToString("00") : none)
                .OrderByDescending(gr => gr.Key == none ? "" : gr.Key),
            _ => rest.GroupBy(c => string.IsNullOrWhiteSpace(c.Meta.Element) ? none : c.Meta.Element!.Trim(), StringComparer.OrdinalIgnoreCase)
                .OrderBy(gr => gr.Key == none ? int.MaxValue : ElementOrder(gr.Key)),
        };
        var any = false;
        foreach (var gr in groups)
        {
            var title = mode switch
            {
                "category" => g.Categories.FirstOrDefault(x => x.Id == gr.Key)?.Name ?? gr.Key,
                "rarity" => gr.Key == none ? "未設定稀有度" : $"{int.Parse(gr.Key)} ★",
                _ => gr.Key == none ? "未設定屬性" : gr.Key,
            };
            if (gr.Key != none) any = true;
            FrameworkElement? icon = null;
            if (mode == "element" && gr.Key != none && ElementService.Find(_elems, gr.Key) is { } def) icon = ElementBadge.Make(g, def, 26, false);
            _groups.Children.Add(Section(title, mode + ":" + gr.Key, gr.ToList(), g, withNotice, icon));
        }
        if (!any && rest.Count > 0 && mode != "category")
        {
            var hint = new InfoBar
            {
                IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational,
                Title = mode == "rarity" ? "還沒有角色設定稀有度" : "還沒有角色設定屬性",
                Message = "可以在「角色管理」為每個角色填寫，或從 JASM 匯入角色資料（會帶入元素、稀有度）。",
            };
            _groups.Children.Insert(0, hint);
        }
    }

    private int ElementOrder(string name)
    {
        var i = _elems.FindIndex(e => Names.SameText(e.Name, name));
        return i < 0 ? int.MaxValue - 1 : i;
    }

    private FrameworkElement Section(string? title, string key, List<CharacterEntry> chars, GameConfig g, HashSet<string> withNotice,
        FrameworkElement? icon = null)
    {
        var gv = new GridView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        ScrollViewer.SetVerticalScrollMode(gv, ScrollMode.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(gv, ScrollBarVisibility.Disabled);
        gv.ItemClick += (_, e) =>
        {
            if (e.ClickedItem is FrameworkElement { Tag: string k }) MainWindow.Current.Navigate("detail", k);
        };
        foreach (var c in chars) gv.Items.Add(Card(c, g, withNotice.Contains(c.Key)));
        if (title == null) return gv;

        var collapsed = _collapsed.Contains(key);
        gv.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        var chevron = Ui.Icon(collapsed ? "\uE76C" : "\uE70D", 12);
        var mods = chars.Sum(c => c.Mods.Count);
        var on = chars.Sum(c => c.EnabledCount);
        var header = new Button
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 6, 12, 6),
            Margin = new Thickness(0, 10, 0, 2),
            Content = Ui.Row(10, chevron, Ui.Text(title, 18, true),
                Ui.Text($"{chars.Count} 個角色　·　{mods} 個 mod（{on} 個啟用）", 13, false, true)),
        };
        if (icon != null && header.Content is StackPanel hp) hp.Children.Insert(1, icon);
        header.Click += (_, _) =>
        {
            if (!_collapsed.Remove(key)) _collapsed.Add(key);
            var c2 = _collapsed.Contains(key);
            gv.Visibility = c2 ? Visibility.Collapsed : Visibility.Visible;
            chevron.Glyph = c2 ? "\uE76C" : "\uE70D";
        };
        var line = Ui.Divider();
        return Ui.Col(0, header, line, gv);
    }

    private Grid Card(CharacterEntry c, GameConfig g, bool hasNotice)
    {
        const double w = 148, h = 196;
        var pinned = g.Pinned.Contains(c.Key, StringComparer.OrdinalIgnoreCase);
        var card = new Grid { Width = w, Height = h + 50, Tag = c.Key, Opacity = c.Meta.IsDisabled ? 0.5 : 1 };
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h) });
        card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var thumb = c.IsLoose
            ? Images.Thumb(null, "?", w, h, 300, 8, 56)
            : Images.Thumb(c.Avatar, c.DisplayName, w, h, 300, 8, 56);
        card.Add(thumb.At(0, 0));
        if (c.IsLoose)
        {
            var warn = Ui.Icon(Glyph.Warning, 40);
            warn.Foreground = Ui.Res("SystemFillColorCautionBrush");
            warn.HorizontalAlignment = HorizontalAlignment.Center;
            card.Add(warn.At(0, 0));
        }
        if (c.EnabledCount > 0)
        {
            var badge = new Border
            {
                Background = Ui.Res("AccentFillColorDefaultBrush"), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock { Text = $"啟用 {c.EnabledCount}", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("TextOnAccentFillColorPrimaryBrush") },
            };
            card.Add(badge.At(0, 0));
        }
        var topIcons = Ui.Row(4);
        topIcons.Margin = new Thickness(6);
        topIcons.VerticalAlignment = VerticalAlignment.Top;
        if (pinned) topIcons.Children.Add(Pill(Glyph.Pin, "SolidBackgroundFillColorBaseBrush", "已釘選"));
        if (hasNotice) topIcons.Children.Add(Pill(Glyph.Update, "SystemFillColorCautionBrush", "有 mod 更新"));
        if (!c.IsLoose && !c.Meta.IsMultiMod &&
            c.Mods.Where(m => m.Enabled).GroupBy(m => m.Skin.ToLowerInvariant()).Any(x => x.Count() > 1))
            topIcons.Children.Add(Pill(Glyph.Warning, "SystemFillColorCautionBrush", "同時啟用了多個 mod，可能會互相衝突"));
        card.Add(topIcons.At(0, 0));

        if (!c.IsLoose && ElementService.Find(_elems, c.Meta.Element) is { } el)
        {
            var eb = new Border
            {
                Background = Ui.Res("SolidBackgroundFillColorBaseBrush"), CornerRadius = new CornerRadius(16),
                Padding = new Thickness(3), Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Child = ElementBadge.Make(g, el, 22),
            };
            card.Add(eb.At(0, 0));
        }

        var name = Ui.Text(c.DisplayName, 14, true);
        var sub = Ui.Text(c.IsLoose ? $"{c.Mods.Count} 個 mod 待整理" : $"{c.Mods.Count} 個 mod", 12, false, true);
        var texts = Ui.Col(0, name, sub);
        texts.Margin = new Thickness(2, 6, 2, 0);
        card.Add(texts.At(0, 1));
        ToolTipService.SetToolTip(card, c.IsLoose ? c.DisplayName : $"{c.DisplayName}\n{c.Category.Name} / {c.Folder}" +
            (c.Meta.Keys.Count > 0 ? "\n別名：" + string.Join("、", c.Meta.Keys.Take(6)) : ""));
        card.ContextFlyout = Menu(c, pinned);
        return card;
    }

    private static Border Pill(string glyph, string brush, string tip)
    {
        var b = new Border
        {
            Background = Ui.Res(brush), CornerRadius = new CornerRadius(10), Padding = new Thickness(5),
            Child = Ui.Icon(glyph, 12),
        };
        ToolTipService.SetToolTip(b, tip);
        return b;
    }

    private MenuFlyout Menu(CharacterEntry c, bool pinned)
    {
        var f = new MenuFlyout();
        f.Items.Add(Ui.MenuItem("開啟", Glyph.List, () => MainWindow.Current.Navigate("detail", c.Key)));
        if (!c.IsLoose)
        {
            f.Items.Add(Ui.MenuItem(pinned ? "取消釘選" : "釘選到最前面", pinned ? Glyph.Unpin : Glyph.Pin, () =>
            {
                var g = Settings.RequireGame;
                if (pinned) g.Pinned.RemoveAll(p => Names.SameText(p, c.Key));
                else g.Pinned.Add(c.Key);
                Settings.Save();
                Render();
            }));
            f.Items.Add(Ui.MenuItem("新增 mod 壓縮檔…", Glyph.Add, () => Ui.Safe(() => ModActions.AddArchives(c))));
        }
        f.Items.Add(Ui.MenuItem("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(c.FullPath))));
        if (c.EnabledCount > 0)
            f.Items.Add(Ui.MenuItem("停用這個角色的所有 mod", Glyph.Power, () => Ui.Safe(() => AppState.Mutate(l => l.DisableAll(c), c.Key))));
        if (c.Mods.Any(m => GameBanana.IsGbUrl(m.Config.ModUrl)))
            f.Items.Add(Ui.MenuItem("檢查 mod 更新", Glyph.Update, () => Ui.Safe(() => ModActions.CheckUpdates(c.Mods))));
        if (!c.IsLoose)
        {
            f.Items.Add(new MenuFlyoutSeparator());
            f.Items.Add(Ui.MenuItem("貼上頭像", Glyph.Paste, () => Ui.Safe(() => ModActions.PasteAvatar(c))));
            f.Items.Add(Ui.MenuItem("選擇頭像…", Glyph.Picture, () => Ui.Safe(() => ModActions.PickAvatar(c))));
            f.Items.Add(Ui.MenuItem("編輯角色…", Glyph.Edit, () => MainWindow.Current.Navigate("manager", c.Key)));
        }
        return f;
    }
}
