using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class NotificationsPage : UserControl, IPage
{
    private readonly StackPanel _panel = new() { Spacing = 12, Padding = new Thickness(20, 8, 24, 20), MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };
    private bool _shown;

    public NotificationsPage()
    {
        Content = new ScrollViewer { Content = _panel };
        Notify.Posted += _ => AppState.RunOnUi(() => { if (_shown) Render(); });
        UpdateChecker.NoticesChanged += () => AppState.RunOnUi(() => { if (_shown) Render(); });
    }

    public void OnShown(object? param)
    {
        _shown = true;
        Render();
    }

    public void OnHidden() => _shown = false;

    private void Render()
    {
        _panel.Children.Clear();
        _panel.Children.Add(Ui.Title("通知"));

        var g = Settings.Game;
        var lib = AppState.Lib;
        _panel.Children.Add(Ui.Grid("*,Auto", null, 8).Add(
            Ui.Header("mod 更新").At(0),
            Ui.Row(8,
                Ui.Btn("立即檢查全部", Glyph.Update, () => Ui.Safe(async () =>
                {
                    var l = AppState.RequireLib;
                    var n = await MainWindow.Current.RunBusy("檢查 GameBanana 更新…", () => AppState.RunUpdateCheck(true, l.AllMods()));
                    if (n == 0) Notify.Success("沒有發現更新");
                    Render();
                })),
                Ui.Btn("清除全部更新通知", Glyph.Clear, () => Ui.Safe(() =>
                {
                    UpdateChecker.ClearAll(Settings.RequireGame);
                    Render();
                }))).At(1)));
        var next = UpdateChecker.NextCheck;
        _panel.Children.Add(Ui.Text((Settings.Current.UpdateCheckEnabled
            ? $"自動檢查已開啟：每 2 小時檢查一次（只檢查超過 1 小時沒檢查、有 GameBanana 網址的 mod）。下次檢查：{(next == null ? "—" : next.Value.ToString("HH:mm"))}"
            : "自動檢查已關閉（可以在設定開啟）。"), 12, false, true, true));
        if (g != null && lib != null)
        {
            var notices = UpdateChecker.Load(g).Notices;
            if (notices.Count == 0) _panel.Children.Add(Ui.Text("目前沒有 mod 更新。", 13, false, true));
            foreach (var n in notices.OrderByDescending(n => n.Found))
            {
                var mod = lib.FindMod(n.ModId) ?? lib.FindModByPath(n.ModPath);
                var notice = n;
                var info = Ui.Col(2, Ui.Text(n.ModName, 15, true),
                    Ui.Text($"{mod?.Owner.DisplayName ?? "（找不到 mod）"}　·　發現於 {n.Found:yyyy/MM/dd HH:mm}", 12, false, true),
                    Ui.Text(string.Join("\n", n.NewFiles), 12, false, false, true));
                var btns = Ui.Row(6);
                if (mod != null)
                {
                    btns.Children.Add(Ui.Btn("下載 / 更新…", Glyph.Download, () => Ui.Safe(() =>
                        GameBananaDialog.RunAsync(mod.Config.ModUrl ?? GameBanana.ModUrl(notice.GbModId), mod.Owner.IsLoose ? null : mod.Owner, mod)), accent: true));
                    btns.Children.Add(Ui.IconBtn(Glyph.OpenWeb, "前往角色頁", () => MainWindow.Current.Navigate("detail", new DetailArgs(mod.Owner.Key, mod.Key))));
                }
                btns.Children.Add(Ui.Btn("忽略", Glyph.Cancel, () => Ui.Safe(() =>
                {
                    var s = UpdateChecker.Load(Settings.RequireGame);
                    s.Notices.RemoveAll(x => x.ModId == notice.ModId && x.ModPath == notice.ModPath);
                    JsonUtil.Save(AppPaths.ModUpdates(Settings.RequireGame.Id), s);
                    Render();
                })));
                var row = Ui.Grid("*,Auto", null, 10);
                row.Add(info.At(0), btns.At(1));
                _panel.Children.Add(Ui.Card(row, 12));
            }
        }

        _panel.Children.Add(Ui.Divider());
        _panel.Children.Add(Ui.Grid("*,Auto", null, 8).Add(
            Ui.Header("本次執行的訊息").At(0),
            Ui.Row(8,
                Ui.Btn("開啟 log 資料夾", Glyph.Folder, () => Ui.Safe(() =>
                {
                    Directory.CreateDirectory(AppPaths.Logs);
                    ModActions.OpenFolder(AppPaths.Logs);
                })),
                Ui.Btn("複製 log 路徑", Glyph.Copy, () => Ui.Safe(() => ClipboardHelper.CopyText(Log.TodayFile)))).At(1)));
        List<NotifyItem> items;
        lock (Notify.History) items = Notify.History.Take(200).ToList();
        if (items.Count == 0) _panel.Children.Add(Ui.Text("還沒有訊息。", 13, false, true));
        foreach (var i in items)
        {
            var icon = i.Level switch
            {
                NotifyLevel.Error => "❌",
                NotifyLevel.Warning => "⚠",
                NotifyLevel.Success => "✔",
                _ => "ℹ",
            };
            _panel.Children.Add(Ui.Col(0,
                Ui.Text($"{icon}  {i.Time:HH:mm:ss}　{i.Title}", 13, true),
                Ui.Text(i.Message, 12, false, true, true)));
        }
    }
}
