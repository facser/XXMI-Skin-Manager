using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XXMISkinManager.Core;
using XXMISkinManager.UI.Forms;

namespace XXMISkinManager.UI.Pages;

public sealed class WelcomePage : UserControl, IPage
{
    private readonly StackPanel _panel = new() { Spacing = 16, MaxWidth = 760, Margin = new Thickness(40) };

    public WelcomePage()
    {
        Content = new ScrollViewer { Content = _panel };
    }

    public void OnShown(object? param)
    {
        _panel.Children.Clear();
        _panel.Children.Add(Ui.Title($"歡迎使用 {AppInfo.Name}"));
        _panel.Children.Add(Ui.Text(
            "給 XXMI / 3DMigoto 遊戲使用的造型 mod 管理器。根據 JASM（Just Another Skin Manager）的功能與操作方式重新製作，" +
            "不限遊戲，並透過 XXMI Launcher 啟動遊戲。mod 設定檔與預設組合的格式和 JASM 相同，可以直接接手 JASM 管理的 mod。",
            15, false, true, true));
        _panel.Children.Add(Ui.Text("⚠ 使用前請先備份你的 Mods 資料夾。", 14, true));

        var hasJasm = JasmImport.Discover().Count > 0;
        _panel.Children.Add(Option("從 JASM 匯入",
            (hasJasm ? "偵測到這台電腦有 JASM 的資料。" : "") +
            "沿用 JASM 的 Mods 資料夾（不會搬動任何 mod），並匯入預設組合、自訂角色，以及完整角色清單、名稱、頭像、屬性圖示。",
            Glyph.Import, () => Ui.Safe(MiscDialogs.ImportJasm), hasJasm));
        _panel.Children.Add(Option("新增遊戲",
            "選擇 XXMI 模型匯入器（例如原神是 GIMI、明日方舟：終末地是 EFMI）後，可以自動找到 Mods 資料夾。",
            Glyph.Add, () => Ui.Safe(async () => { await GameEditDialog.RunAsync(null); }), !hasJasm));
        _panel.Children.Add(Ui.Text("之後都可以在「設定」頁面再次匯入或新增其他遊戲。", 13, false, true, true));
    }

    private static Border Option(string title, string desc, string glyph, Action onClick, bool accent)
    {
        var btn = Ui.Btn(title, glyph, onClick, accent: accent);
        btn.MinWidth = 200;
        var g = Ui.Grid("*,Auto", null, 16);
        g.Add(Ui.Col(6, Ui.Header(title), Ui.Text(desc, 13, false, true, true)).At(0), btn.At(1));
        return Ui.Card(g, 20);
    }
}
