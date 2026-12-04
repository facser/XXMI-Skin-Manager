using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Forms;

public static class GameBananaDialog
{
    public static async Task RunAsync(string url, CharacterEntry? target, ModEntry? updateOf)
    {
        var id = GameBanana.ParseModId(url) ?? throw new UserError("請使用 GameBanana mod 網址（…/mods/12345）");
        var (profile, files) = await MainWindow.Current.RunBusy("讀取 GameBanana 資料…", async () =>
        {
            var p = await GameBanana.GetProfile(id);
            var f = await GameBanana.GetFiles(id);
            return (p, f);
        });
        if (files.Count == 0) throw new UserError("這個 mod 沒有可下載的檔案");

        var baseline = updateOf?.Config.LastChecked ?? updateOf?.Config.DateAdded;
        var notice = updateOf == null ? null : UpdateChecker.NoticeFor(UpdateChecker.Load(Settings.RequireGame), updateOf);
        if (notice != null) baseline = updateOf!.Config.DateAdded ?? baseline;

        var img = new Image { Stretch = Stretch.UniformToFill };
        var imgBox = new Border { Width = 260, Height = 150, CornerRadius = new CornerRadius(8), Background = Ui.Res("ControlFillColorDefaultBrush"), Child = img };
        byte[]? imgBytes = null;
        if (profile.Images.Count > 0)
        {
            _ = Task.Run(async () =>
            {
                var data = await GameBanana.DownloadImage(profile.Images[0]);
                if (data == null) return;
                imgBytes = data;
                AppState.RunOnUi(async () => img.Source = await Images.FromBytes(data, 520));
            });
        }

        var list = new ListView { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 360 };
        foreach (var f in files)
        {
            var isNew = baseline != null && f.Added > baseline;
            var title = Ui.Row(8, Ui.Text(f.Name, 14, true));
            if (isNew)
            {
                var badge = new Border
                {
                    Background = Ui.Res("AccentFillColorDefaultBrush"), CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1), Child = Ui.Text("新", 12, true),
                };
                ((TextBlock)badge.Child).Foreground = Ui.Res("TextOnAccentFillColorPrimaryBrush");
                title.Children.Add(badge);
            }
            var info = Ui.Text($"{Names.FormatSize(f.Size)}　·　{f.Added:yyyy/MM/dd HH:mm}　·　下載 {f.Downloads} 次", 12, false, true);
            var row = Ui.Col(2, title, info);
            if (!string.IsNullOrWhiteSpace(f.Description)) row.Children.Add(Ui.Text(f.Description, 12, false, true, true));
            row.Padding = new Thickness(0, 6, 0, 6);
            list.Items.Add(row);
        }
        list.SelectedIndex = 0;

        var header = Ui.Col(6,
            Ui.Text(profile.Name ?? "（沒有名稱）", 20, true),
            Ui.Text($"作者：{profile.Author ?? "?"}　分類：{profile.Category ?? "?"}" + (profile.Version != null ? $"　版本：{profile.Version}" : ""), 13, false, true),
            Ui.Btn("在瀏覽器開啟", Glyph.OpenWeb, () => Ui.Safe(() => ModActions.OpenUrl(profile.Url))));
        var top = Ui.Row(16, imgBox, header);
        var body = Ui.Col(12, top, Ui.Text("選擇要下載的檔案：", 14, true), list);
        if (notice != null)
            body.Children.Insert(1, new InfoBar
            {
                IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "發現更新",
                Message = string.Join("\n", notice.NewFiles),
            });
        body.Width = 640;

        var r = await Dialogs.Show("從 GameBanana 下載", body, "下載並安裝", "只下載", "關閉", maxWidth: 760);
        if (r == ContentDialogResult.None) return;
        if (list.SelectedIndex < 0) throw new UserError("請選擇檔案");
        var file = files[list.SelectedIndex];

        using var cts = new CancellationTokenSource();
        var progress = new Progress<double>(p => MainWindow.Current.SetBusy($"下載中… {p:P0}", p));
        var path = await MainWindow.Current.RunBusy($"下載 {file.Name}…", () => GameBanana.Download(id, file, progress, cts.Token));

        if (r == ContentDialogResult.Secondary)
        {
            Notify.Success("已下載", path);
            ModActions.OpenFolder(Path.GetDirectoryName(path)!);
            return;
        }
        if (!Archive.IsArchive(path)) throw new UserError("下載的檔案不是 zip / rar / 7z，請手動處理：" + path);
        await InstallerDialog.RunAsync(path, target ?? updateOf?.Owner, new GbContext
        {
            Url = profile.Url,
            Name = profile.Name,
            Author = profile.Author,
            Version = profile.Version,
            Image = imgBytes,
            ImageExt = profile.Images.Count > 0 ? Path.GetExtension(profile.Images[0]) : ".jpg",
            UpdateOf = updateOf,
        });
    }
}
