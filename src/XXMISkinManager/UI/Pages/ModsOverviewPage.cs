using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Pages;

public sealed class ModsOverviewPage : UserControl, IPage
{
    private sealed record NodeData(string Text, CharacterEntry? Ch, ModEntry? Mod, string Path)
    {
        public override string ToString() => Text;
    }

    private readonly TreeView _tree = new() { SelectionMode = TreeViewSelectionMode.Single };
    private readonly TextBox _search = new() { PlaceholderText = "搜尋後按 Enter…", Width = 300 };
    private readonly TextBlock _count = Ui.Text("", 13, false, true);
    private readonly CheckBox _onlyEnabled = Ui.Check("只顯示啟用中的 mod", false);
    private bool _shown;

    public ModsOverviewPage()
    {
        var expand = Ui.Btn("全部展開", Glyph.Down, () => SetExpanded(true));
        var collapse = Ui.Btn("全部收合", Glyph.Up, () => SetExpanded(false));
        var head = Ui.Grid("Auto,*,Auto", null, 12);
        head.Add(Ui.Col(2, Ui.Title("Mod 總覽"), _count).At(0),
            Ui.Row(8, _search, _onlyEnabled, expand, collapse).At(2));
        head.Padding = new Thickness(20, 8, 20, 10);

        var root = Ui.Grid(null, "Auto,*");
        _tree.Margin = new Thickness(12, 0, 12, 12);
        root.Add(head.At(0, 0), _tree.At(0, 1));
        Content = root;

        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter) Render();
        };
        _onlyEnabled.Checked += (_, _) => Render();
        _onlyEnabled.Unchecked += (_, _) => Render();
        _tree.RightTapped += OnRightTapped;
        _tree.DoubleTapped += (_, e) =>
        {
            if (FindNode(e.OriginalSource as DependencyObject)?.Content is NodeData d && (d.Mod != null || d.Ch != null))
            {
                var ch = d.Mod?.Owner ?? d.Ch!;
                MainWindow.Current.Navigate("detail", new DetailArgs(ch.Key, d.Mod?.Key));
            }
        };
        AppState.LibraryChanged += _ => { if (_shown) Render(); };
    }

    public void OnShown(object? param)
    {
        _shown = true;
        Render();
    }

    public void OnHidden() => _shown = false;

    private void Render()
    {
        _tree.RootNodes.Clear();
        var lib = AppState.Lib;
        if (lib == null) return;
        var q = _search.Text.Trim();
        var chars = lib.Characters;
        int nChar = 0, nMod = 0;
        foreach (var cat in lib.Game.Categories)
        {
            var catNode = new TreeViewNode { Content = new NodeData(cat.Name, null, null, lib.CategoryDir(cat)), IsExpanded = true };
            foreach (var ch in chars.Where(c => c.Category.Id == cat.Id).OrderBy(c => c.IsLoose ? 0 : 1).ThenBy(c => c.DisplayName, StringComparer.CurrentCulture))
            {
                var mods = ch.Mods.Where(m => _onlyEnabled.IsChecked != true || m.Enabled);
                var chMatch = q.Length == 0 || ch.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                              ch.Meta.Keys.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase));
                if (!chMatch) mods = mods.Where(m => m.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                                     m.Folder.Contains(q, StringComparison.OrdinalIgnoreCase));
                var list = mods.ToList();
                if (!chMatch && list.Count == 0) continue;
                if (_onlyEnabled.IsChecked == true && list.Count == 0) continue;
                var chNode = new TreeViewNode
                {
                    Content = new NodeData($"{ch.DisplayName}　（{ch.EnabledCount} / {ch.Mods.Count}）", ch, null, ch.FullPath),
                    IsExpanded = q.Length > 0,
                };
                foreach (var m in list.OrderBy(m => m.DisplayName, StringComparer.CurrentCulture))
                {
                    var added = m.Added.ToString("yyyy/MM/dd");
                    chNode.Children.Add(new TreeViewNode
                    {
                        Content = new NodeData($"{(m.Enabled ? "●" : "○")} {m.DisplayName}　（{m.Folder}，加入 {added}）", ch, m, m.FullPath),
                    });
                    nMod++;
                }
                catNode.Children.Add(chNode);
                nChar++;
            }
            _tree.RootNodes.Add(catNode);
        }
        _count.Text = $"{nChar} 個角色、{nMod} 個 mod　·　雙擊開啟角色頁，右鍵可以執行自訂指令";
    }

    private void SetExpanded(bool on)
    {
        void Walk(TreeViewNode n)
        {
            n.IsExpanded = on;
            foreach (var c in n.Children) Walk(c);
        }
        foreach (var r in _tree.RootNodes) Walk(r);
        if (!on) foreach (var r in _tree.RootNodes) r.IsExpanded = true;
    }

    private TreeViewNode? FindNode(DependencyObject? d)
    {
        while (d != null && d is not TreeViewItem) d = VisualTreeHelper.GetParent(d);
        return d is TreeViewItem item ? _tree.NodeFromContainer(item) : null;
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (FindNode(e.OriginalSource as DependencyObject)?.Content is not NodeData d) return;
        var f = new MenuFlyout();
        var ch = d.Mod?.Owner ?? d.Ch;
        if (ch != null)
            f.Items.Add(Ui.MenuItem("前往角色頁", Glyph.OpenWeb, () => MainWindow.Current.Navigate("detail", new DetailArgs(ch.Key, d.Mod?.Key))));
        f.Items.Add(Ui.MenuItem("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(d.Path))));
        if (d.Mod != null)
            f.Items.Add(Ui.MenuItem(d.Mod.Enabled ? "停用" : "啟用", Glyph.Power, () => Ui.Safe(() => ModActions.Toggle(d.Mod))));

        var cmds = Commands.Load().Commands;
        if (cmds.Count > 0)
        {
            var sub = new MenuFlyoutSubItem { Text = "執行指令", Icon = Ui.Icon(Glyph.Command) };
            foreach (var c in cmds)
            {
                var cmd = c;
                sub.Items.Add(Ui.MenuItem(cmd.Name + (cmd.NeedsTarget ? "" : "（不使用資料夾）"), null, () => Ui.Safe(async () =>
                {
                    if (!await Dialogs.Confirm("執行指令", $"要對這個資料夾執行「{cmd.Name}」嗎？\n{d.Path}", "執行")) return;
                    Commands.Run(cmd, d.Path);
                    Notify.Info("已開始執行", cmd.Name + "（可以在「自訂指令」頁面查看輸出）");
                })));
            }
            f.Items.Add(sub);
        }
        f.ShowAt(_tree, e.GetPosition(_tree));
        e.Handled = true;
    }
}
