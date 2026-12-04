using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class PresetsPage : UserControl, IPage
{
    private readonly ListView _list = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly StackPanel _detail = new() { Spacing = 10 };
    private readonly InfoBar _f10Bar = new()
    {
        Severity = InfoBarSeverity.Informational, IsClosable = false, Title = "沒有開啟自動 F10",
        Message = "套用預設組合後，記得切到遊戲按 F10 讓 3DMigoto 重新載入。",
    };
    private List<Preset> _presets = new();
    private string? _selected;
    private bool _shown;

    public PresetsPage()
    {
        var sync = Ui.Check("切換預設組合時自動保存 / 還原按鍵狀態", Settings.Game?.AutoSyncPreferences ?? false, v =>
        {
            var g = Settings.Game;
            if (g == null) return;
            g.AutoSyncPreferences = v;
            Settings.Save();
        });
        sync.Tip("切換前把目前 mod 的狀態存起來，切換後把組合保存的狀態寫回 d3dx_user.ini");
        sync.Loaded += (_, _) => sync.IsChecked = Settings.Game?.AutoSyncPreferences ?? false;

        var manual = new Expander
        {
            Header = "手動控制按鍵狀態",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Ui.Col(8,
                Ui.Btn("保存啟用中 mod 的目前狀態", Glyph.Save, () => Ui.Safe(async () =>
                {
                    var n = await AppState.Mutate(l => UserIni.SaveToMods(Settings.RequireGame, l.AllMods()), null, false);
                    Notify.Success("已保存", $"{n} 個 mod 的按鍵狀態");
                }), "從 d3dx_user.ini 讀取，存進每個 mod 的設定檔"),
                Ui.Btn("寫回啟用中 mod 保存的狀態", Glyph.Keyboard, () => Ui.Safe(async () =>
                {
                    var n = await AppState.Mutate(l => UserIni.ApplyFromMods(Settings.RequireGame, l.AllMods()));
                    Notify.Success("已寫回 d3dx_user.ini", $"{n} 個 mod；需要 F10 才會生效");
                })),
                Ui.Btn("重設按鍵狀態…", Glyph.Clear, () => Ui.Safe(MiscDialogs.ResetPreferences))),
        };

        var left = Ui.Grid(null, "Auto,Auto,Auto,Auto,*", 0, 10);
        left.Padding = new Thickness(20, 8, 12, 20);
        left.Width = 400;
        left.Add(
            Ui.Grid("*,Auto", null, 8).Add(Ui.Title("預設組合").At(0),
                Ui.Row(6, Ui.Btn("新增", Glyph.Add, () => Ui.Safe(Create)),
                    Ui.IconBtn(Glyph.Shuffle, "隨機切換 mod", () => Ui.Safe(MiscDialogs.Randomize))).At(1)).At(0, 0),
            sync.At(0, 1), manual.At(0, 2), _f10Bar.At(0, 3), _list.At(0, 4));

        var right = new ScrollViewer { Content = _detail, Padding = new Thickness(20, 8, 24, 20) };
        var root = Ui.Grid("Auto,*");
        root.Add(left.At(0), right.At(1));
        Content = root;

        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _presets.Count)
            {
                _selected = _presets[_list.SelectedIndex].Name;
                RenderDetail();
            }
        };
        AppState.LibraryChanged += _ => { if (_shown) RenderDetail(); };
    }

    public void OnShown(object? param)
    {
        _shown = true;
        _f10Bar.IsOpen = !Settings.Current.AutoF10;
        Reload();
    }

    public void OnHidden() => _shown = false;

    private void Reload()
    {
        var ps = AppState.Presets;
        _presets = ps?.List() ?? new();
        _list.Items.Clear();
        foreach (var p in _presets)
        {
            var missing = p.Data.Mods.Count(e => e.IsMissing);
            var title = Ui.Row(6, Ui.Text(p.Name, 15, true));
            if (p.Data.IsReadOnly) title.Children.Add(Ui.Icon(Glyph.Lock, 12));
            var sub = $"{p.Data.Mods.Count} 個 mod　·　{p.Data.Created:yyyy/MM/dd}" + (missing > 0 ? $"　·　⚠ {missing} 個找不到" : "");
            var row = Ui.Col(2, title, Ui.Text(sub, 12, false, true));
            row.Padding = new Thickness(0, 6, 0, 6);
            var menu = new MenuFlyout();
            var name = p.Name;
            menu.Items.Add(Ui.MenuItem("套用", Glyph.Accept, () => Ui.Safe(() => ApplyAsync(name))));
            menu.Items.Add(Ui.MenuItem("重新命名…", Glyph.Edit, () => Ui.Safe(() => Rename(name))));
            menu.Items.Add(Ui.MenuItem("複製", Glyph.Copy, () => Ui.Safe(() => Duplicate(name))));
            menu.Items.Add(Ui.MenuItem("刪除…", Glyph.Delete, () => Ui.Safe(() => Delete(name))));
            row.ContextFlyout = menu;
            _list.Items.Add(row);
        }
        var idx = _selected == null ? -1 : _presets.FindIndex(p => p.Name == _selected);
        _list.SelectedIndex = idx >= 0 ? idx : _presets.Count > 0 ? 0 : -1;
        if (_presets.Count == 0) RenderDetail();
    }

    public static async Task ApplyAsync(string name)
    {
        var ps = AppState.RequirePresets;
        var g = Settings.RequireGame;
        if (!await Dialogs.Confirm("套用預設組合", $"要套用「{name}」嗎？\n組合裡的 mod 會啟用，其他 mod 會停用。", "套用")) return;
        var r = await MainWindow.Current.RunBusy("套用預設組合中…", () => AppState.Mutate(_ => ps.Apply(name, g.AutoSyncPreferences)));
        var msg = $"啟用 {r.Enabled} 個、停用 {r.Disabled} 個" + (r.PrefsWritten > 0 ? $"、還原 {r.PrefsWritten} 個 mod 的按鍵狀態" : "");
        if (r.Missing.Count > 0)
            Notify.Warn($"已套用「{name}」，但有 {r.Missing.Count} 個 mod 找不到", msg + "\n請到「預設組合」頁面尋找替代 mod");
        else Notify.Success($"已套用「{name}」", msg);
    }

    private async Task Create()
    {
        if (await MiscDialogs.CreatePreset()) Reload();
    }

    private async Task Rename(string name)
    {
        var nw = await Dialogs.Prompt("重新命名", "新名稱", name);
        if (nw == null || nw == name) return;
        AppState.RequirePresets.Rename(name, nw);
        _selected = Names.Safe(nw);
        Reload();
    }

    private Task Duplicate(string name)
    {
        AppState.RequirePresets.Duplicate(name);
        Reload();
        return Task.CompletedTask;
    }

    private async Task Delete(string name)
    {
        if (!await Dialogs.Confirm("刪除預設組合", $"要永久刪除「{name}」嗎？（mod 本身不受影響）", "刪除")) return;
        AppState.RequirePresets.Delete(name);
        if (_selected == name) _selected = null;
        Reload();
    }

    private void Move(string name, int dir)
    {
        var names = _presets.Select(p => p.Name).ToList();
        var i = names.IndexOf(name);
        var j = i + dir;
        if (i < 0 || j < 0 || j >= names.Count) return;
        (names[i], names[j]) = (names[j], names[i]);
        AppState.RequirePresets.Reorder(names);
        Reload();
    }

    private void RenderDetail()
    {
        _detail.Children.Clear();
        var ps = AppState.Presets;
        var lib = AppState.Lib;
        if (ps == null || lib == null)
        {
            _detail.Children.Add(Ui.Text("請先設定遊戲", 14, false, true));
            return;
        }
        var p = _selected == null ? null : ps.Get(_selected);
        if (p == null)
        {
            _detail.Children.Add(Ui.Text(_presets.Count == 0
                ? "還沒有預設組合。先在角色頁把想要的 mod 開好，再按左上角「新增」，就能一鍵切換整套 mod。"
                : "選擇左邊的預設組合查看內容", 14, false, true, true));
            return;
        }
        var name = p.Name;
        var ro = p.Data.IsReadOnly;
        _detail.Children.Add(Ui.Title(name));
        _detail.Children.Add(Ui.Text($"建立於 {p.Data.Created:yyyy/MM/dd HH:mm}　·　{p.Data.Mods.Count} 個 mod" + (ro ? "　·　唯讀" : ""), 13, false, true));

        var roBox = Ui.Check("唯讀（防止修改內容）", ro, v => Ui.Safe(() =>
        {
            ps.SetReadOnly(name, v);
            Reload();
        }));
        _detail.Children.Add(Ui.Row(8,
            Ui.Btn("套用", Glyph.Accept, () => Ui.Safe(() => ApplyAsync(name)), accent: true),
            Ui.Btn("加入 mod…", Glyph.Add, () => Ui.Safe(async () =>
            {
                var mods = await MiscDialogs.PickMods("加入 mod 到預設組合", true);
                if (mods.Count == 0) return;
                await Task.Run(() => ps.AddMods(name, mods));
                Reload();
            })),
            Ui.Btn("保存目前按鍵狀態", Glyph.Save, () => Ui.Safe(async () =>
            {
                var n = await Task.Run(() => ps.SavePreferencesToPreset(name));
                Notify.Success("已保存到預設組合", $"{n} 個 mod 有按鍵狀態");
                Reload();
            }), "把組合內 mod 目前在 d3dx_user.ini 的狀態存進這個組合"),
            Ui.IconBtn(Glyph.Edit, "重新命名", () => Ui.Safe(() => Rename(name))),
            Ui.IconBtn(Glyph.Copy, "複製", () => Ui.Safe(() => Duplicate(name))),
            Ui.IconBtn(Glyph.Up, "上移", () => Move(name, -1)),
            Ui.IconBtn(Glyph.Down, "下移", () => Move(name, 1)),
            Ui.IconBtn(Glyph.Delete, "刪除", () => Ui.Safe(() => Delete(name)))));
        _detail.Children.Add(roBox);
        _detail.Children.Add(Ui.Divider());

        foreach (var e in p.Data.Mods.OrderBy(e => ps.Resolve(e)?.Owner.DisplayName ?? "~").ThenBy(e => e.CustomName))
        {
            var m = ps.Resolve(e);
            var entry = e;
            var g = Ui.Grid("Auto,*,Auto", null, 12);
            g.Padding = new Thickness(0, 4, 0, 4);
            var thumb = Images.Thumb(m?.Image, m?.DisplayName ?? e.CustomName ?? "?", 96, 54, 192, 4, 18);
            var texts = Ui.Col(2);
            if (m != null)
            {
                texts.Children.Add(Ui.Text(m.DisplayName, 14, true));
                var added = DateTime.TryParse(e.AddedAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("yyyy/MM/dd") : "—";
                texts.Children.Add(Ui.Text($"{m.Owner.DisplayName}　·　{(m.Enabled ? "目前啟用中" : "目前停用")}　·　加入組合 {added}" +
                                           (e.Preferences is { Count: > 0 } ? $"　·　{e.Preferences.Count} 個按鍵狀態" : ""), 12, false, true));
            }
            else
            {
                var warn = Ui.Row(6, Ui.Icon(Glyph.Warning, 14), Ui.Text((e.CustomName ?? Path.GetFileName(e.FullPath)) + "（找不到）", 14, true));
                ((FontIcon)warn.Children[0]).Foreground = Ui.Res("SystemFillColorCautionBrush");
                texts.Children.Add(warn);
                texts.Children.Add(Ui.Text("原本位置：" + e.FullPath, 12, false, true, true));
            }
            var btns = Ui.Row(4);
            if (m != null)
                btns.Children.Add(Ui.IconBtn(Glyph.OpenWeb, "前往角色頁", () =>
                    MainWindow.Current.Navigate("detail", new DetailArgs(m.Owner.Key, m.Key))));
            else
                btns.Children.Add(Ui.Btn("尋找替代…", Glyph.Search, () => Ui.Safe(async () =>
                {
                    var pick = await MiscDialogs.PickMods("選擇替代的 mod", false);
                    if (pick.Count == 0) return;
                    await Task.Run(() => ps.ReplaceMissing(name, entry, pick[0]));
                    Reload();
                })));
            btns.Children.Add(Ui.IconBtn(Glyph.Delete, "從組合移除", () => Ui.Safe(() =>
            {
                ps.RemoveMod(name, entry);
                Reload();
            })));
            g.Add(thumb.At(0), texts.At(1), btns.At(2));
            _detail.Children.Add(g);
        }
        if (p.Data.Mods.Count == 0) _detail.Children.Add(Ui.Text("這個組合是空的：套用時會停用所有 mod。", 13, false, true));
    }
}
