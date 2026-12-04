using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class ModPane : UserControl
{
    private readonly StackPanel _panel = new() { Spacing = 10 };
    private ModEntry? _m;
    private Func<Task>? _save;
    private int _version;

    public ModPane()
    {
        Content = _panel;
        ShowEmpty("選擇一個 mod 查看詳細資料");
    }

    private void ShowEmpty(string text)
    {
        _panel.Children.Clear();
        _save = null;
        _m = null;
        _panel.Children.Add(Ui.Text(text, 14, false, true, true).Margin(0, 20, 0, 0));
        _panel.Children.Add(Ui.Text("快捷鍵：空白鍵 開 / 關、Delete 刪除、F5 重新讀取、Esc 返回、Ctrl+S 儲存", 12, false, true, true));
    }

    public void SaveIfAny()
    {
        if (_save != null) Ui.Safe(_save);
    }

    public void Show(ModEntry? m, IList<ModEntry> selection)
    {
        _version++;
        if (m == null)
        {
            if (selection.Count > 1) ShowMulti(selection);
            else ShowEmpty("選擇一個 mod 查看詳細資料");
            return;
        }
        _m = m;
        Build(m);
    }

    private void ShowMulti(IList<ModEntry> sel)
    {
        _panel.Children.Clear();
        _save = null;
        _m = null;
        _panel.Children.Add(Ui.Header($"已選取 {sel.Count} 個 mod"));
        _panel.Children.Add(Ui.Text($"{sel.Count(x => x.Enabled)} 個啟用中", 13, false, true));
        foreach (var b in new[]
                 {
                     Ui.Btn("全部啟用", Glyph.Accept, () => Ui.Safe(() => ModActions.SetEnabled(sel, true))),
                     Ui.Btn("全部停用", Glyph.Power, () => Ui.Safe(() => ModActions.SetEnabled(sel, false))),
                     Ui.Btn("移動到其他角色…", Glyph.Move, () => Ui.Safe(() => ModActions.MoveDialog(sel))),
                     Ui.Btn("檢查更新", Glyph.Update, () => Ui.Safe(() => ModActions.CheckUpdates(sel))),
                     Ui.Btn("刪除（移到垃圾桶）…", Glyph.Delete, () => Ui.Safe(() => ModActions.Delete(sel))),
                 })
        {
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            _panel.Children.Add(b);
        }
    }

    private void Build(ModEntry m)
    {
        var version = _version;
        var game = Settings.RequireGame;
        _panel.Children.Clear();

        var img = Images.Thumb(m.Image, m.DisplayName, 364, 205, 728, 8, 48);
        ToolTipService.SetToolTip(img, "可以把圖片（或圖片網址 / GameBanana 網址）拖到這裡");
        DropHelper.Enable(img, "設為預覽圖", async p =>
        {
            if (p.Bitmap != null) await ModActions.SetModImage(m, p.Bitmap, ".png");
            else if (p.Paths.FirstOrDefault(FileOps.IsImage) is { } f) await ModActions.SetModImage(m, await File.ReadAllBytesAsync(f), Path.GetExtension(f));
            else if (GameBanana.IsGbUrl(p.Url))
            {
                await GameBanana.FillModInfo(m, p.Url!, false);
                await AppState.RefreshAsync(m.Owner.Key);
            }
            else if (p.Url != null && Uri.TryCreate(p.Url, UriKind.Absolute, out var u))
            {
                var data = await GameBanana.DownloadImage(u.ToString()) ?? throw new UserError("無法下載圖片");
                await ModActions.SetModImage(m, data, Path.GetExtension(u.AbsolutePath));
            }
        });
        _panel.Children.Add(img);
        var imgBtns = Ui.Row(6,
            Ui.IconBtn(Glyph.Picture, "選擇圖片…", () => Ui.Safe(() => ModActions.PickModImage(m))),
            Ui.IconBtn(Glyph.Paste, "貼上剪貼簿的圖片", () => Ui.Safe(() => ModActions.PasteModImage(m))),
            Ui.IconBtn(Glyph.Copy, "複製圖片", () => Ui.Safe(() => ModActions.CopyModImage(m))),
            Ui.IconBtn(Glyph.Clear, "清除圖片", () => Ui.Safe(() => ModActions.ClearModImage(m))));
        _panel.Children.Add(imgBtns);

        var enabled = new ToggleSwitch { IsOn = m.Enabled, OnContent = "啟用中", OffContent = "已停用" };
        enabled.Toggled += (_, _) =>
        {
            if (enabled.IsOn != m.Enabled) Ui.Safe(() => ModActions.Toggle(m));
        };
        _panel.Children.Add(Ui.Grid("*,Auto", null, 8).Add(
            enabled.At(0),
            Ui.Btn("只啟用這個", Glyph.Accept, () => Ui.Safe(() => ModActions.EnableOnly(m)), "啟用這個並停用同造型的其他 mod").At(1)));

        var notice = UpdateChecker.NoticeFor(UpdateChecker.Load(game), m);
        if (notice != null)
        {
            var bar = new InfoBar
            {
                IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "GameBanana 有新檔案",
                Message = string.Join("\n", notice.NewFiles.Take(5)),
            };
            bar.ActionButton = Ui.Btn("下載 / 更新…", Glyph.Download, () =>
                Ui.Safe(() => GameBananaDialog.RunAsync(m.Config.ModUrl ?? GameBanana.ModUrl(notice.GbModId), m.Owner.IsLoose ? null : m.Owner, m)));
            _panel.Children.Add(bar);
            _panel.Children.Add(Ui.Btn("忽略這次更新", Glyph.Cancel, () => Ui.Safe(async () =>
            {
                UpdateChecker.Dismiss(game, m);
                await AppState.RefreshAsync(m.Owner.Key);
            })));
        }

        var name = Ui.Box("顯示名稱", m.Config.CustomName ?? "", m.PlainName);
        var folder = Ui.Box("資料夾名稱", m.PlainName);
        var author = Ui.Box("作者", m.Config.Author ?? "");
        var ver = Ui.Box("版本", m.Config.Version ?? "");
        var url = Ui.Box("Mod 網址", m.Config.ModUrl ?? "", "https://gamebanana.com/mods/…");
        var note = Ui.Box("備註（顯示在清單的「備註」欄）", m.Config.Description ?? "", "", true);

        var urlBtns = Ui.Row(6,
            Ui.IconBtn(Glyph.OpenWeb, "在瀏覽器開啟", () => Ui.Safe(() => ModActions.OpenUrl(url.Text))),
            Ui.IconBtn(Glyph.Copy, "複製網址", () => Ui.Safe(() => ClipboardHelper.CopyText(url.Text))),
            Ui.Btn("取得資訊", Glyph.Download, () => Ui.Safe(async () =>
            {
                if (!GameBanana.IsGbUrl(url.Text)) throw new UserError("只支援 GameBanana 網址");
                await MainWindow.Current.RunBusy("讀取 GameBanana…", () => GameBanana.FillModInfo(m, url.Text, string.IsNullOrWhiteSpace(name.Text)));
                await AppState.RefreshAsync(m.Owner.Key);
                Notify.Success("已更新 mod 資訊");
            }), "從 GameBanana 取得名稱、作者、版本、預覽圖"),
            Ui.Btn("下載", Glyph.Download, () => Ui.Safe(() =>
                GameBananaDialog.RunAsync(url.Text, m.Owner.IsLoose ? null : m.Owner, m)), "開啟 GameBanana 下載 / 更新視窗"));

        ComboBox? skin = null;
        if (m.Owner.Meta.Skins.Count > 0)
        {
            var items = new List<object> { "（預設造型）" };
            items.AddRange(m.Owner.Meta.Skins);
            var idx = m.Skin.Length == 0 ? 0 : m.Owner.Meta.Skins.FindIndex(s => Names.SameText(s, m.Skin)) + 1;
            skin = Ui.Combo("遊戲內造型", items, Math.Max(0, idx), 220);
        }

        var allInis = SafeAllInis(m.FullPath);
        var iniItems = new List<object> { "自動（讀取所有 ini）" };
        iniItems.AddRange(allInis.Select(p => (object)Path.GetRelativePath(m.FullPath, p)));
        iniItems.Add("忽略按鍵（不讀取 ini）");
        var iniIdx = m.Config.IgnoreIni ? iniItems.Count - 1
            : m.Config.IniFullPath != null ? Math.Max(0, allInis.FindIndex(p => Names.SameText(p, m.Config.IniFullPath)) + 1) : 0;
        var iniBox = Ui.Combo("按鍵要讀取哪個 ini", iniItems, iniIdx, 300);

        _save = async () =>
        {
            var cfg = m.Config;
            cfg.CustomName = name.Text;
            cfg.Author = author.Text;
            cfg.Version = ver.Text;
            cfg.ModUrl = url.Text;
            cfg.Description = note.Text;
            if (skin != null) cfg.CharacterSkinOverride = skin.SelectedIndex <= 0 ? null : skin.SelectedItem as string;
            if (iniBox.SelectedIndex == 0) cfg.SetIni(null, false);
            else if (iniBox.SelectedIndex == iniItems.Count - 1) cfg.SetIni(null, true);
            else cfg.SetIni(allInis[iniBox.SelectedIndex - 1], false);
            var newFolder = folder.Text.Trim();
            await AppState.Mutate(l =>
            {
                cfg.Save();
                if (newFolder.Length > 0 && newFolder != m.PlainName) l.RenameFolder(m, newFolder);
            }, m.Owner.Key, newFolder != m.PlainName);
            Notify.Success("已儲存", m.DisplayName);
        };

        var save = Ui.Btn("儲存（Ctrl+S）", Glyph.Save, () => Ui.Safe(_save), accent: true);
        var open = Ui.Btn("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(m.FullPath)));

        _panel.Children.Add(name);
        _panel.Children.Add(folder);
        _panel.Children.Add(Ui.Grid("*,*", null, 8).Add(author.At(0), ver.At(1)));
        _panel.Children.Add(url);
        _panel.Children.Add(urlBtns);
        _panel.Children.Add(note);
        if (skin != null) _panel.Children.Add(skin);
        _panel.Children.Add(iniBox);
        _panel.Children.Add(Ui.Row(8, save, open));

        var presets = m.Config.Id == Guid.Empty ? new List<string>()
            : AppState.Presets?.MembershipMap().GetValueOrDefault(m.Config.Id) ?? new List<string>();
        var info = new List<string>
        {
            $"加入日期：{m.Added:yyyy/MM/dd HH:mm}",
            $"上次檢查更新：{(m.Config.LastChecked is { } lc ? lc.ToString("yyyy/MM/dd HH:mm") : "—")}",
            $"所在預設組合：{(presets.Count == 0 ? "—" : string.Join("、", presets))}",
        };
        _panel.Children.Add(Ui.Divider());
        _panel.Children.Add(Ui.Text(string.Join("\n", info), 12, false, true, true));

        var prefCount = m.Config.Preferences.Count;
        _panel.Children.Add(Ui.Divider());
        _panel.Children.Add(Ui.Header("按鍵狀態"));
        _panel.Children.Add(Ui.Text(prefCount == 0
            ? "還沒有保存狀態。啟用 mod、在遊戲裡切好後按「保存目前狀態」，之後就能一鍵還原（預設組合也會用到）。"
            : $"已保存 {prefCount} 個狀態值。", 12, false, true, true));
        _panel.Children.Add(Ui.Row(6,
            Ui.Btn("保存目前狀態", Glyph.Save, () => Ui.Safe(async () =>
            {
                if (!m.Enabled) throw new UserError("只有啟用中的 mod 才能讀取目前狀態");
                await AppState.Mutate(_ => UserIni.SaveToMods(game, [m]), m.Owner.Key, false);
                Notify.Success("已保存按鍵狀態");
            }), "從 d3dx_user.ini 讀取這個 mod 目前的狀態"),
            Ui.Btn("寫回", Glyph.Keyboard, () => Ui.Safe(async () =>
            {
                if (m.Config.Preferences.Count == 0) throw new UserError("還沒有保存狀態");
                await AppState.Mutate(_ => UserIni.ApplyFromMods(game, [m]), m.Owner.Key);
                Notify.Success("已寫回 d3dx_user.ini", "需要 F10 才會生效");
            }), "把保存的狀態寫回 d3dx_user.ini")));

        _panel.Children.Add(Ui.Divider());
        _panel.Children.Add(Ui.Header("按鍵切換"));
        var keysPanel = new StackPanel { Spacing = 8 };
        keysPanel.Children.Add(new ProgressRing { IsActive = true, Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Left });
        _panel.Children.Add(keysPanel);
        _ = LoadKeys(m, keysPanel, version);
    }

    private static List<string> SafeAllInis(string dir)
    {
        try
        {
            return Directory.EnumerateFiles(dir, "*.ini", SearchOption.AllDirectories)
                .Where(f => !Names.SameText(Path.GetFileName(f), "desktop.ini"))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch { return new List<string>(); }
    }

    private async Task LoadKeys(ModEntry m, StackPanel panel, int version)
    {
        List<KeyBind> keys;
        try { keys = await Task.Run(() => KeyBinds.Parse(m)); }
        catch (Exception e)
        {
            panel.Children.Clear();
            panel.Children.Add(Ui.Text("讀取 ini 失敗：" + e.Message, 12, false, true, true));
            return;
        }
        if (version != _version) return;
        panel.Children.Clear();
        if (m.Config.IgnoreIni)
        {
            panel.Children.Add(Ui.Text("這個 mod 設定為忽略按鍵。", 12, false, true));
            return;
        }
        if (keys.Count == 0)
        {
            panel.Children.Add(Ui.Text("這個 mod 沒有按鍵切換。", 12, false, true));
            return;
        }
        foreach (var k in keys) panel.Children.Add(KeyCard(m, k));
    }

    private UIElement KeyCard(ModEntry m, KeyBind k)
    {
        var col = new StackPanel { Spacing = 6 };
        var keyText = Ui.Text(k.Key, 16, true);
        var title = Ui.Grid("*,Auto", null, 6);
        var labels = Ui.Col(0, keyText);
        if (k.Back.Length > 0) labels.Children.Add(Ui.Text("反向：" + k.Back, 12, false, true));
        var editMenu = new MenuFlyout();
        editMenu.Items.Add(Ui.MenuItem("修改按鍵…", Glyph.Edit, () => Ui.Safe(() => EditKey(m, k, "key"))));
        editMenu.Items.Add(Ui.MenuItem(k.Back.Length > 0 ? "修改反向按鍵…" : "（這個按鍵沒有反向鍵）", Glyph.Edit, () =>
        {
            if (k.Back.Length > 0) Ui.Safe(() => EditKey(m, k, "back"));
        }));
        var edit = new DropDownButton { Content = Ui.Icon(Glyph.Edit, 14), Flyout = editMenu };
        ToolTipService.SetToolTip(edit, "修改這個按鍵（會直接修改 mod 的 ini，第一次修改前自動備份）");
        title.Add(labels.At(0), edit.At(1));
        col.Children.Add(title);

        var note = new TextBox { Text = k.Note, PlaceholderText = "這個按鍵的用途…（例如：切換外套）" };
        note.LostFocus += (_, _) =>
        {
            if (note.Text.Trim() == k.Note) return;
            k.Note = note.Text.Trim();
            Ui.Safe(() => KeyBinds.SetNote(m, k.Id, note.Text));
        };
        col.Children.Add(note);

        if (k.States.Count > 0)
        {
            col.Children.Add(Ui.Text($"循環切換 {k.States.Count} 個狀態：", 12, false, true));
            foreach (var s in k.States)
            {
                var sn = new TextBox { Text = s.Note, PlaceholderText = "狀態說明…" };
                sn.LostFocus += (_, _) =>
                {
                    if (sn.Text.Trim() == s.Note) return;
                    s.Note = sn.Text.Trim();
                    Ui.Safe(() => KeyBinds.SetNote(m, $"{k.Id}#{s.Value}", sn.Text));
                };
                col.Children.Add(Ui.Grid("44,*", null, 6).Add(Ui.Text(s.Value, 13, true).At(0), sn.At(1)));
            }
        }
        if (k.Targets.Count > 1 || k.Targets.Any(t => t.File.Contains('/')))
            col.Children.Add(Ui.Text("來源：" + string.Join("、", k.Targets.Select(t => $"{t.File} [{t.Section}]")), 11, false, true, true));
        return Ui.Card(col, 12);
    }

    private async Task EditKey(ModEntry m, KeyBind k, string field)
    {
        var raw = field == "key" ? k.RawKey : k.RawBack;
        var box = Ui.Box("新的按鍵（3DMigoto 格式）", raw);
        box.MinWidth = 380;
        var help = Ui.Text("範例：VK_UP、VK_F1、ctrl 1、no_shift VK_OEM_2、alt VK_NUMPAD5\n多個鍵用空白分開；no_ 開頭代表「不可按住」。", 12, false, true, true);
        var r = await Dialogs.Show($"修改按鍵：{(field == "key" ? k.Key : k.Back)}", Ui.Col(8, box, help), "修改",
            validate: () => string.IsNullOrWhiteSpace(box.Text) || box.Text.Contains(';') ? "按鍵不可為空，也不可包含分號" : null);
        if (r != ContentDialogResult.Primary) return;
        var value = box.Text;
        await AppState.Mutate(_ => KeyBinds.SetKey(m, k.Id, field, value), m.Owner.Key);
        Notify.Success("已修改按鍵", $"{KeyBinds.Pretty(value)}（原本的 ini 已備份為 .xsm_bak）");
    }
}
