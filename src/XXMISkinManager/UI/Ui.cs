using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI;

public static class Ui
{
    public static Brush Res(string key)
    {
        try
        {
            if (Application.Current.Resources.TryGetValue(key, out var v) && v is Brush b) return b;
        }
        catch { }
        return new SolidColorBrush(Colors.Transparent);
    }

    public static Brush Rgb(byte a, byte r, byte g, byte b) => new SolidColorBrush(ColorHelper.FromArgb(a, r, g, b));

    public static TextBlock Text(string text, double size = 14, bool bold = false, bool secondary = false, bool wrap = false)
    {
        var t = new TextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = wrap ? TextWrapping.WrapWholeWords : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        if (secondary) t.Foreground = Res("TextFillColorSecondaryBrush");
        return t;
    }

    public static TextBlock Title(string text) => Text(text, 26, true);
    public static TextBlock Header(string text) => Text(text, 18, true);

    public static FontIcon Icon(string glyph, double size = 16) => new() { Glyph = glyph, FontSize = size };

    public static Button Btn(string text, string? glyph, Action? onClick, string? tip = null, bool accent = false)
    {
        UIElement content = glyph == null
            ? Text(text)
            : text.Length == 0
                ? Icon(glyph)
                : Row(8, Icon(glyph), Text(text));
        var b = new Button { Content = content, VerticalAlignment = VerticalAlignment.Center };
        if (accent) b.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        if (onClick != null) b.Click += (_, _) => onClick();
        if (tip != null) ToolTipService.SetToolTip(b, tip);
        return b;
    }

    public static Button IconBtn(string glyph, string tip, Action onClick)
    {
        var b = Btn("", glyph, onClick, tip);
        b.Padding = new Thickness(8, 6, 8, 6);
        return b;
    }

    public static StackPanel Row(double spacing, params UIElement[] items)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var i in items) s.Children.Add(i);
        return s;
    }

    public static StackPanel Col(double spacing, params UIElement[] items)
    {
        var s = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
        foreach (var i in items) s.Children.Add(i);
        return s;
    }

    public static Border Card(UIElement child, double padding = 16)
    {
        return new Border
        {
            Child = child,
            Padding = new Thickness(padding),
            CornerRadius = new CornerRadius(8),
            Background = Res("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = Res("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
        };
    }

    public static Grid Grid(string? cols = null, string? rows = null, double colSpacing = 0, double rowSpacing = 0)
    {
        var g = new Grid { ColumnSpacing = colSpacing, RowSpacing = rowSpacing };
        if (cols != null) foreach (var c in cols.Split(',')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Len(c) });
        if (rows != null) foreach (var r in rows.Split(',')) g.RowDefinitions.Add(new RowDefinition { Height = Len(r) });
        return g;
    }

    public static GridLength Len(string s)
    {
        s = s.Trim();
        if (s == "Auto") return GridLength.Auto;
        if (s.EndsWith('*')) return new GridLength(s.Length == 1 ? 1 : double.Parse(s[..^1]), GridUnitType.Star);
        return new GridLength(double.Parse(s));
    }

    public static T At<T>(this T e, int col, int row = 0, int colSpan = 1, int rowSpan = 1) where T : FrameworkElement
    {
        Microsoft.UI.Xaml.Controls.Grid.SetColumn(e, col);
        Microsoft.UI.Xaml.Controls.Grid.SetRow(e, row);
        if (colSpan > 1) Microsoft.UI.Xaml.Controls.Grid.SetColumnSpan(e, colSpan);
        if (rowSpan > 1) Microsoft.UI.Xaml.Controls.Grid.SetRowSpan(e, rowSpan);
        return e;
    }

    public static T Tip<T>(this T e, string tip) where T : DependencyObject
    {
        ToolTipService.SetToolTip(e, tip);
        return e;
    }

    public static T Margin<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement
    {
        e.Margin = new Thickness(l, t, r, b);
        return e;
    }

    public static Grid Add(this Grid g, params FrameworkElement[] items)
    {
        foreach (var i in items) g.Children.Add(i);
        return g;
    }

    public static TextBox Box(string header, string text = "", string placeholder = "", bool multiline = false)
    {
        var t = new TextBox { Header = header.Length > 0 ? header : null, Text = text, PlaceholderText = placeholder };
        if (multiline)
        {
            t.AcceptsReturn = true;
            t.TextWrapping = TextWrapping.Wrap;
            t.MinHeight = 70;
            t.MaxHeight = 180;
        }
        return t;
    }

    public static CheckBox Check(string text, bool value, Action<bool>? changed = null)
    {
        var c = new CheckBox { Content = text, IsChecked = value };
        if (changed != null)
        {
            c.Checked += (_, _) => changed(true);
            c.Unchecked += (_, _) => changed(false);
        }
        return c;
    }

    public static ComboBox Combo(string header, IEnumerable<object> items, int selected = 0, double minWidth = 160)
    {
        var c = new ComboBox { MinWidth = minWidth };
        if (header.Length > 0) c.Header = header;
        foreach (var i in items) c.Items.Add(i);
        if (c.Items.Count > 0) c.SelectedIndex = Math.Clamp(selected, 0, c.Items.Count - 1);
        return c;
    }

    public static MenuFlyoutItem MenuItem(string text, string? glyph, Action onClick)
    {
        var m = new MenuFlyoutItem { Text = text };
        if (glyph != null) m.Icon = Icon(glyph);
        m.Click += (_, _) => onClick();
        return m;
    }

    public static Border Divider() => new() { Height = 1, Background = Res("DividerStrokeColorDefaultBrush"), Margin = new Thickness(0, 4, 0, 4) };

    public static async void Safe(Func<Task> work)
    {
        try { await work(); }
        catch (Exception e) { Notify.Error(e); }
    }

    public static void Safe(Action work)
    {
        try { work(); }
        catch (Exception e) { Notify.Error(e); }
    }
}

public static class Glyph
{
    public const string Play = "", Refresh = "", Folder = "", Delete = "", Add = "",
        Edit = "", Copy = "", Paste = "", Search = "", Setting = "", Person = "",
        Home = "", List = "", Pin = "", Unpin = "", Download = "", Import = "",
        Export = "", Shuffle = "", Save = "", Warning = "", Bell = "", Command = "",
        Filter = "", Sort = "", Back = "", Link = "", OpenWeb = "", Picture = "",
        Clear = "", Move = "", Keyboard = "", Up = "", Down = "", Lock = "",
        Accept = "", Cancel = "", Grid = "", Info = "", Power = "", Admin = "",
        Preset = "", More = "", Lightning = "", Library = "", Update = "", Stop = "";
}

public enum NotifyLevel { Info, Success, Warning, Error }

public sealed record NotifyItem(DateTime Time, NotifyLevel Level, string Title, string Message);

public static class Notify
{
    public static readonly List<NotifyItem> History = new();
    public static event Action<NotifyItem>? Posted;

    private static void Post(NotifyLevel level, string title, string msg)
    {
        var item = new NotifyItem(DateTime.Now, level, title, msg);
        lock (History) History.Insert(0, item);
        Posted?.Invoke(item);
    }

    public static void Info(string title, string msg = "") => Post(NotifyLevel.Info, title, msg);
    public static void Success(string title, string msg = "") => Post(NotifyLevel.Success, title, msg);
    public static void Warn(string title, string msg = "") => Post(NotifyLevel.Warning, title, msg);

    public static void Error(Exception e, string title = "發生錯誤")
    {
        if (e is AggregateException ae && ae.InnerExceptions.Count == 1) e = ae.InnerExceptions[0];
        if (e is UserError) Post(NotifyLevel.Warning, title == "發生錯誤" ? "無法完成" : title, e.Message);
        else if (e is OperationCanceledException) Post(NotifyLevel.Info, "已取消", "");
        else
        {
            Log.Error(e, title);
            Post(NotifyLevel.Error, title, e.Message + "\n（詳細內容已寫入 log）");
        }
    }
}

public static class Dialogs
{
    public static XamlRoot? Root { get; set; }
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task<ContentDialogResult> Show(string title, object content, string primary, string? secondary = null,
        string close = "取消", Func<string?>? validate = null, double maxWidth = 0, ContentDialogButton defaultButton = ContentDialogButton.Primary)
    {
        await Gate.WaitAsync();
        try
        {
            var err = new InfoBar { Severity = InfoBarSeverity.Warning, IsClosable = false, IsOpen = false, Margin = new Thickness(0, 8, 0, 0) };
            var body = new StackPanel();
            if (content is UIElement el) body.Children.Add(el);
            else body.Children.Add(Ui.Text(content?.ToString() ?? "", wrap: true));
            body.Children.Add(err);
            var d = new ContentDialog
            {
                Title = title,
                Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 14, 0) },
                PrimaryButtonText = primary,
                CloseButtonText = close,
                DefaultButton = defaultButton,
                XamlRoot = Root,
                RequestedTheme = (Root?.Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default,
            };
            if (secondary != null) d.SecondaryButtonText = secondary;
            if (maxWidth > 0)
            {
                d.Resources["ContentDialogMaxWidth"] = maxWidth;
                body.MinWidth = Math.Min(maxWidth - 80, 900);
            }
            if (validate != null)
            {
                d.PrimaryButtonClick += (_, a) =>
                {
                    string? msg;
                    try { msg = validate(); }
                    catch (Exception e) { msg = e.Message; }
                    if (msg != null)
                    {
                        err.Message = msg;
                        err.IsOpen = true;
                        a.Cancel = true;
                    }
                };
            }
            return await d.ShowAsync();
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task<bool> Confirm(string title, string message, string yes = "確定", string no = "取消")
        => await Show(title, message, yes, null, no) == ContentDialogResult.Primary;

    public static async Task Alert(string title, string message)
        => await Show(title, message, "確定", null, "", defaultButton: ContentDialogButton.Primary);

    public static async Task<string?> Prompt(string title, string label, string text = "", string placeholder = "", bool allowEmpty = false)
    {
        var box = Ui.Box(label, text, placeholder);
        box.MinWidth = 360;
        box.Loaded += (_, _) => { box.Focus(FocusState.Programmatic); box.SelectAll(); };
        var r = await Show(title, box, "確定", validate: () => !allowEmpty && string.IsNullOrWhiteSpace(box.Text) ? "請輸入內容" : null);
        return r == ContentDialogResult.Primary ? box.Text.Trim() : null;
    }

    public static async Task<T?> Pick<T>(string title, string label, IList<T> items, Func<T, string> text) where T : class
    {
        if (items.Count == 0) return null;
        var combo = Ui.Combo(label, items.Select(text), 0, 360);
        var r = await Show(title, combo, "確定");
        return r == ContentDialogResult.Primary && combo.SelectedIndex >= 0 ? items[combo.SelectedIndex] : null;
    }

    public static async Task ShowReport(string title, string text)
    {
        var t = new TextBox
        {
            Text = text, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            MinWidth = 560, MinHeight = 200, MaxHeight = 480,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(t, ScrollBarVisibility.Auto);
        await Show(title, t, "確定", null, "", maxWidth: 760);
    }
}

public static class Images
{
    private static readonly Dictionary<string, ImageSource> Cache = new();
    private static readonly LinkedList<string> Order = new();

    private static string CacheKey(string path, int w)
    {
        long ticks = 0;
        try { ticks = File.GetLastWriteTimeUtc(path).Ticks; } catch { }
        return $"{path}|{w}|{ticks}";
    }

    public static async Task<ImageSource?> Load(string? path, int decodeWidth = 0)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var key = CacheKey(path, decodeWidth);
        if (Cache.TryGetValue(key, out var hit)) return hit;
        byte[] bytes;
        try { bytes = await File.ReadAllBytesAsync(path); }
        catch { return null; }
        ImageSource? bmp = Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase)
            ? await SvgFromBytes(bytes, decodeWidth)
            : await FromBytes(bytes, decodeWidth);
        if (bmp == null) return null;
        Cache[key] = bmp;
        Order.AddLast(key);
        while (Order.Count > 500)
        {
            Cache.Remove(Order.First!.Value);
            Order.RemoveFirst();
        }
        return bmp;
    }

    public static async Task<SvgImageSource?> SvgFromBytes(byte[] bytes, int width = 0)
    {
        try
        {
            var svg = new SvgImageSource();
            if (width > 0) svg.RasterizePixelWidth = width;
            using var ms = new MemoryStream(bytes);
            var status = await svg.SetSourceAsync(ms.AsRandomAccessStream());
            return status == SvgImageSourceLoadStatus.Success ? svg : null;
        }
        catch { return null; }
    }

    public static async Task<BitmapImage?> FromBytes(byte[] bytes, int decodeWidth = 0)
    {
        try
        {
            var bmp = new BitmapImage();
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            using var ms = new MemoryStream(bytes);
            await bmp.SetSourceAsync(ms.AsRandomAccessStream());
            return bmp;
        }
        catch { return null; }
    }

    public static async void Set(Image img, string? path, int decodeWidth = 0)
    {
        img.Tag = path;
        img.Source = null;
        var bmp = await Load(path, decodeWidth);
        if (Equals(img.Tag, path)) img.Source = bmp;
    }

    public static void Invalidate(string? path)
    {
        if (path == null) return;
        foreach (var k in Cache.Keys.Where(k => k.StartsWith(path + "|", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            Cache.Remove(k);
            Order.Remove(k);
        }
    }

    public static Grid Thumb(string? path, string fallback, double width, double height, int decodeWidth, double corner = 6, double fontSize = 28)
    {
        var g = new Grid
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(corner),
            Background = Ui.Res("ControlFillColorDefaultBrush"),
        };
        var t = Ui.Text(string.IsNullOrEmpty(fallback) ? "?" : fallback[..1].ToUpperInvariant(), fontSize, true, true);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        g.Children.Add(t);
        if (path != null)
        {
            var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(img);
            Set(img, path, decodeWidth);
        }
        return g;
    }
}

public static class ElementBadge
{
    public static FrameworkElement Make(GameConfig g, ElementDef e, double size, bool tooltip = true)
    {
        FrameworkElement el;
        var path = ElementService.IconPath(g, e);
        if (path != null)
        {
            var img = new Image { Width = size, Height = size, Stretch = Stretch.Uniform };
            Images.Set(img, path, (int)(size * 2));
            el = img;
        }
        else
        {
            var (r, gr, b) = ElementService.AutoColor(e);
            var t = new TextBlock
            {
                Text = e.Name.Length > 0 ? e.Name[..1].ToUpperInvariant() : "?",
                FontSize = Math.Max(9, size * 0.5),
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            el = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
                Background = Ui.Rgb(255, r, gr, b), Child = t,
            };
        }
        if (tooltip) ToolTipService.SetToolTip(el, e.Name);
        return el;
    }
}
