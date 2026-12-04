using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI;

public static class ModActions
{
    public static void OpenFolder(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path)) throw new UserError("找不到：" + path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    public static void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new UserError("沒有網址");
        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    public static string CharLabel(CharacterEntry c) =>
        c.IsLoose ? c.DisplayName : $"{c.DisplayName}（{c.Category.Name}）";

    public static List<CharacterEntry> Targets()
    {
        var lib = AppState.RequireLib;
        var order = lib.Game.Categories.Select(c => c.Id).ToList();
        return lib.Characters.Where(c => !c.IsLoose)
            .OrderBy(c => order.IndexOf(c.Category.Id))
            .ThenBy(c => c.DisplayName, StringComparer.CurrentCulture)
            .ToList();
    }

    public static async Task Toggle(ModEntry m) =>
        await AppState.Mutate(l => l.Toggle(m), m.Owner.Key);

    public static async Task SetEnabled(IList<ModEntry> mods, bool on)
    {
        if (mods.Count == 0) return;
        var keys = mods.Select(m => m.Owner.Key).Distinct().ToList();
        await AppState.Mutate(l =>
        {
            foreach (var m in mods) l.SetEnabled(m, on);
        }, keys.Count == 1 ? keys[0] : null);
    }

    public static async Task EnableOnly(ModEntry m) =>
        await AppState.Mutate(l => l.EnableExclusive(m), m.Owner.Key);

    public static async Task Delete(IList<ModEntry> mods)
    {
        if (mods.Count == 0) return;
        var names = string.Join("\n", mods.Take(8).Select(m => "• " + m.DisplayName)) + (mods.Count > 8 ? $"\n…等 {mods.Count} 個" : "");
        if (!await Dialogs.Confirm("刪除 mod", $"要把這些 mod 移到垃圾桶嗎？\n{names}\n\n（可以在「設定 → 開啟垃圾桶」找回）", "移到垃圾桶")) return;
        var keys = mods.Select(m => m.Owner.Key).Distinct().ToList();
        await AppState.Mutate(l =>
        {
            foreach (var m in mods) l.Delete(m);
        }, keys.Count == 1 ? keys[0] : null);
        Notify.Success("已移到垃圾桶", $"{mods.Count} 個 mod");
    }

    public static async Task MoveDialog(IList<ModEntry> mods)
    {
        if (mods.Count == 0) return;
        var targets = Targets();
        var target = await Dialogs.Pick($"移動 {mods.Count} 個 mod", "移到哪個角色", targets, CharLabel);
        if (target == null) return;
        await AppState.Mutate(l =>
        {
            foreach (var m in mods) l.Move(m, target);
        });
        Notify.Success("已移動", $"{mods.Count} 個 mod → {target.DisplayName}");
    }

    public static async Task SkinDialog(IList<ModEntry> mods, CharacterEntry owner)
    {
        if (mods.Count == 0) return;
        var items = new List<string> { "（預設造型）" };
        items.AddRange(owner.Meta.Skins);
        var pick = await Dialogs.Pick("指定造型", "這些 mod 屬於哪個遊戲內造型", items, s => s);
        if (pick == null) return;
        var skin = pick == items[0] ? "" : pick;
        await AppState.Mutate(l =>
        {
            foreach (var m in mods)
            {
                m.Config.CharacterSkinOverride = skin;
                m.Config.Save();
            }
        }, owner.Key, false);
    }

    public static async Task SetModImage(ModEntry m, byte[] data, string ext)
    {
        await AppState.Mutate(_ =>
        {
            var p = Library.SaveImage(m.FullPath, ModConfig.CoverName, data, ext);
            m.Config.SetImageRelative(p);
            m.Config.Save();
            Images.Invalidate(p);
        }, m.Owner.Key, false);
    }

    public static async Task PickModImage(ModEntry m)
    {
        var f = Picker.File("選擇預覽圖", Picker.Images);
        if (f == null) return;
        await SetModImage(m, await File.ReadAllBytesAsync(f), Path.GetExtension(f));
    }

    public static async Task PasteModImage(ModEntry m)
    {
        var img = await ClipboardHelper.GetImage() ?? throw new UserError("剪貼簿裡沒有圖片");
        await SetModImage(m, img.Data, img.Ext);
    }

    public static async Task ClearModImage(ModEntry m)
    {
        await AppState.Mutate(_ =>
        {
            Library.ClearImage(m.FullPath, ModConfig.CoverName);
            m.Config.ImagePathRaw = null;
            m.Config.Save();
        }, m.Owner.Key, false);
    }

    public static async Task CopyModImage(ModEntry m)
    {
        if (m.Image == null) throw new UserError("這個 mod 沒有預覽圖");
        await ClipboardHelper.CopyImage(m.Image);
        Notify.Success("已複製圖片");
    }

    public static async Task SetAvatar(CharacterEntry ch, byte[] data, string ext)
    {
        if (ch.IsLoose) return;
        await AppState.Mutate(_ =>
        {
            var p = Library.SaveImage(ch.FullPath, CharacterMeta.AvatarName, data, ext);
            Images.Invalidate(p);
        }, ch.Key, false);
    }

    public static async Task PickAvatar(CharacterEntry ch)
    {
        var f = Picker.File("選擇角色頭像", Picker.Images);
        if (f == null) return;
        await SetAvatar(ch, await File.ReadAllBytesAsync(f), Path.GetExtension(f));
    }

    public static async Task PasteAvatar(CharacterEntry ch)
    {
        var img = await ClipboardHelper.GetImage() ?? throw new UserError("剪貼簿裡沒有圖片");
        await SetAvatar(ch, img.Data, img.Ext);
    }

    public static async Task AddArchives(CharacterEntry? target)
    {
        var files = Picker.Files("選擇 mod 壓縮檔", Picker.Archives, Picker.All);
        await InstallPaths(files, target);
    }

    public static async Task AddFolder(CharacterEntry? target)
    {
        var d = Picker.Folder("選擇 mod 資料夾");
        if (d != null) await InstallPaths([d], target);
    }

    public static async Task InstallPaths(IEnumerable<string> paths, CharacterEntry? target)
    {
        foreach (var p in paths.ToList())
        {
            if (File.Exists(p) && FileOps.IsImage(p)) continue;
            try { await InstallerDialog.RunAsync(p, target); }
            catch (Exception e) { Notify.Error(e, "安裝失敗：" + Path.GetFileName(p)); }
        }
    }

    public static async Task HandleDrop(DropPayload p, CharacterEntry? target)
    {
        if (p.Paths.Count > 0)
        {
            await InstallPaths(p.Paths, target);
            return;
        }
        if (p.Url != null)
        {
            if (!GameBanana.IsGbUrl(p.Url)) throw new UserError("目前只支援 GameBanana 的 mod 網址");
            await GameBananaDialog.RunAsync(p.Url, target, null);
        }
    }

    public static async Task CheckUpdates(IList<ModEntry> mods)
    {
        var withUrl = mods.Where(m => GameBanana.IsGbUrl(m.Config.ModUrl)).ToList();
        if (withUrl.Count == 0) throw new UserError("這些 mod 都沒有 GameBanana 網址");
        var n = await MainWindow.Current.RunBusy($"檢查 {withUrl.Count} 個 mod 的更新…", () => AppState.RunUpdateCheck(true, withUrl));
        if (n == 0) Notify.Success("沒有發現更新");
        await AppState.RefreshAsync(withUrl.Count == 1 ? withUrl[0].Owner.Key : null);
    }

    public static MenuFlyout ModMenu(ModEntry m, Func<IList<ModEntry>> selection)
    {
        IList<ModEntry> Sel()
        {
            var s = selection();
            return s.Contains(m) ? s : new List<ModEntry> { m };
        }
        var f = new MenuFlyout();
        f.Items.Add(Ui.MenuItem(m.Enabled ? "停用" : "啟用", Glyph.Power, () => Ui.Safe(() => SetEnabled(Sel(), !m.Enabled))));
        f.Items.Add(Ui.MenuItem("只啟用這個（停用同造型其他 mod）", Glyph.Accept, () => Ui.Safe(() => EnableOnly(m))));
        f.Items.Add(new MenuFlyoutSeparator());
        f.Items.Add(Ui.MenuItem("開啟資料夾", Glyph.Folder, () => Ui.Safe(() => OpenFolder(m.FullPath))));
        if (m.Config.ModUrl != null)
            f.Items.Add(Ui.MenuItem("開啟 mod 網頁", Glyph.OpenWeb, () => Ui.Safe(() => OpenUrl(m.Config.ModUrl))));
        if (GameBanana.IsGbUrl(m.Config.ModUrl))
        {
            f.Items.Add(Ui.MenuItem("GameBanana 下載 / 更新…", Glyph.Download,
                () => Ui.Safe(() => GameBananaDialog.RunAsync(m.Config.ModUrl!, m.Owner.IsLoose ? null : m.Owner, m))));
            f.Items.Add(Ui.MenuItem("檢查更新", Glyph.Update, () => Ui.Safe(() => CheckUpdates(Sel()))));
        }
        f.Items.Add(new MenuFlyoutSeparator());
        f.Items.Add(Ui.MenuItem("貼上預覽圖", Glyph.Paste, () => Ui.Safe(() => PasteModImage(m))));
        f.Items.Add(Ui.MenuItem("選擇預覽圖…", Glyph.Picture, () => Ui.Safe(() => PickModImage(m))));
        if (m.Image != null) f.Items.Add(Ui.MenuItem("複製預覽圖", Glyph.Copy, () => Ui.Safe(() => CopyModImage(m))));
        f.Items.Add(new MenuFlyoutSeparator());
        f.Items.Add(Ui.MenuItem("移動到其他角色…", Glyph.Move, () => Ui.Safe(() => MoveDialog(Sel()))));
        if (m.Owner.Meta.Skins.Count > 0)
            f.Items.Add(Ui.MenuItem("指定造型…", Glyph.Person, () => Ui.Safe(() => SkinDialog(Sel(), m.Owner))));
        f.Items.Add(Ui.MenuItem("刪除（移到垃圾桶）", Glyph.Delete, () => Ui.Safe(() => Delete(Sel()))));
        return f;
    }
}
