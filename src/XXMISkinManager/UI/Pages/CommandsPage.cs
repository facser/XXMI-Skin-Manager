using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class CommandsPage : UserControl, IPage
{
    private readonly StackPanel _defs = new() { Spacing = 8 };
    private readonly ListView _running = new() { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 220 };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
        FontFamily = new FontFamily("Consolas"), FontSize = 13, MinHeight = 260,
    };
    private readonly TextBox _input = new() { PlaceholderText = "輸入文字後按 Enter 送給程式" };
    private readonly CheckBox _autoScroll = Ui.Check("自動捲到最下面", true);
    private RunningCommand? _current;
    private bool _shown;

    public CommandsPage()
    {
        ScrollViewer.SetVerticalScrollBarVisibility(_output, ScrollBarVisibility.Auto);
        var left = Ui.Col(12,
            Ui.Title("自訂指令"),
            Ui.Text("定義常用的程式或腳本，可以直接執行，或在「Mod 總覽」對某個 mod / 角色資料夾執行（參數裡的 {{TargetPath}} 會換成資料夾路徑）。", 13, false, true, true),
            Ui.Btn("新增指令", Glyph.Add, () => Ui.Safe(Create), accent: true),
            _defs);
        left.Padding = new Thickness(20, 8, 12, 20);

        var kill = Ui.Btn("結束程序", Glyph.Stop, () => _current?.Kill());
        var clear = Ui.Btn("清除已結束的", Glyph.Clear, () =>
        {
            Commands.RemoveExited();
            RenderRunning();
        });
        var right = Ui.Col(10,
            Ui.Header("執行中的指令（本次開啟程式後）"),
            _running,
            Ui.Row(8, kill, clear, _autoScroll),
            _output, _input);
        right.Padding = new Thickness(12, 8, 24, 20);

        var root = Ui.Grid("*,*");
        root.Add(new ScrollViewer { Content = left }.At(0), new ScrollViewer { Content = right }.At(1));
        Content = root;

        _running.SelectionChanged += (_, _) =>
        {
            var list = RunningList();
            Attach(_running.SelectedIndex >= 0 && _running.SelectedIndex < list.Count ? list[_running.SelectedIndex] : null);
        };
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter || _current == null) return;
            if (!_current.CanWriteInput)
            {
                Notify.Warn("這個指令不能輸入文字", "只有沒有勾選「使用系統開啟」「顯示視窗」的指令可以");
                return;
            }
            _current.Write(_input.Text);
            _input.Text = "";
        };
        Commands.RunningChanged += () => AppState.RunOnUi(() => { if (_shown) RenderRunning(); });
    }

    public void OnShown(object? param)
    {
        _shown = true;
        RenderDefs();
        RenderRunning();
    }

    public void OnHidden() => _shown = false;

    private static List<RunningCommand> RunningList()
    {
        lock (Commands.Running) return Commands.Running.ToList();
    }

    private void RenderDefs()
    {
        _defs.Children.Clear();
        var store = Commands.Load();
        if (store.Commands.Count == 0)
        {
            _defs.Children.Add(Ui.Text("還沒有指令。", 13, false, true));
            return;
        }
        foreach (var c in store.Commands)
        {
            var cmd = c;
            var info = Ui.Col(2, Ui.Text(cmd.Name, 15, true), Ui.Text(cmd.FullCommand, 12, false, true, true));
            if (cmd.NeedsTarget) info.Children.Add(Ui.Text("需要資料夾：請在「Mod 總覽」對資料夾按右鍵執行", 12, false, true));
            var flags = new List<string>();
            if (cmd.RunAsAdmin) flags.Add("系統管理員");
            if (cmd.UseShellExecute) flags.Add("系統開啟");
            if (cmd.CreateWindow) flags.Add("顯示視窗");
            if (cmd.KillOnExit) flags.Add("隨本程式結束");
            if (flags.Count > 0) info.Children.Add(Ui.Text(string.Join("、", flags), 12, false, true));
            var run = Ui.Btn("執行", Glyph.Play, () => Ui.Safe(async () =>
            {
                if (!await Dialogs.Confirm("執行指令", $"要執行「{cmd.Name}」嗎？\n{cmd.FullCommand}", "執行")) return;
                var rc = Commands.Run(cmd, null);
                RenderRunning();
                Attach(rc);
            }));
            run.IsEnabled = !cmd.NeedsTarget;
            var edit = Ui.IconBtn(Glyph.Edit, "編輯", () => Ui.Safe(async () =>
            {
                var s = Commands.Load();
                var target = s.Commands.FirstOrDefault(x => x.Id == cmd.Id);
                if (target == null) return;
                if (await MiscDialogs.EditCommand(target) == null) return;
                Commands.Save(s);
                RenderDefs();
            }));
            var del = Ui.IconBtn(Glyph.Delete, "刪除", () => Ui.Safe(async () =>
            {
                if (!await Dialogs.Confirm("刪除指令", $"要刪除「{cmd.Name}」嗎？", "刪除")) return;
                var s = Commands.Load();
                s.Commands.RemoveAll(x => x.Id == cmd.Id);
                Commands.Save(s);
                RenderDefs();
            }));
            var g = Ui.Grid("*,Auto", null, 10);
            g.Add(info.At(0), Ui.Row(6, run, edit, del).At(1));
            _defs.Children.Add(Ui.Card(g, 12));
        }
    }

    private async Task Create()
    {
        var c = await MiscDialogs.EditCommand(null);
        if (c == null) return;
        var s = Commands.Load();
        s.Commands.Add(c);
        Commands.Save(s);
        RenderDefs();
    }

    private void RenderRunning()
    {
        var list = RunningList();
        _running.Items.Clear();
        foreach (var r in list)
            _running.Items.Add(Ui.Text($"{(r.HasExited ? "■ 已結束" : "▶ 執行中")}　{r.Def.Name}　{r.Started:HH:mm:ss}" +
                                       (r.TargetPath != null ? $"　→ {Path.GetFileName(r.TargetPath)}" : ""), 13));
        if (_current != null)
        {
            var i = list.IndexOf(_current);
            if (i >= 0) _running.SelectedIndex = i;
        }
    }

    private void Attach(RunningCommand? rc)
    {
        if (_current != null) _current.OutputReceived -= OnOutput;
        _current = rc;
        if (rc == null)
        {
            _output.Text = "";
            return;
        }
        lock (rc.Output) _output.Text = rc.Output.ToString();
        rc.OutputReceived += OnOutput;
        ScrollToEnd();
    }

    private void OnOutput(string line)
    {
        AppState.RunOnUi(() =>
        {
            if (_current == null) return;
            lock (_current.Output) _output.Text = _current.Output.ToString();
            ScrollToEnd();
        });
    }

    private void ScrollToEnd()
    {
        if (_autoScroll.IsChecked != true) return;
        _output.SelectionStart = _output.Text.Length;
    }
}
