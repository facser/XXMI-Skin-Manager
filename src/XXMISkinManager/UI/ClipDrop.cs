using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI;

public static class ClipboardHelper
{
    public static async Task<(byte[] Data, string Ext)?> GetImage()
    {
        var view = Clipboard.GetContent();
        if (view.Contains(StandardDataFormats.StorageItems))
        {
            var items = await view.GetStorageItemsAsync();
            var f = items.Select(i => i.Path).FirstOrDefault(p => !string.IsNullOrEmpty(p) && FileOps.IsImage(p));
            if (f != null) return (await File.ReadAllBytesAsync(f), Path.GetExtension(f));
        }
        if (view.Contains(StandardDataFormats.Bitmap))
        {
            var r = await view.GetBitmapAsync();
            using var s = await r.OpenReadAsync();
            return (await ToPng(s), ".png");
        }
        if (view.Contains(StandardDataFormats.Text))
        {
            var t = (await view.GetTextAsync()).Trim().Trim('"');
            if (File.Exists(t) && FileOps.IsImage(t)) return (await File.ReadAllBytesAsync(t), Path.GetExtension(t));
        }
        return null;
    }

    public static async Task<byte[]> ToPng(IRandomAccessStream s)
    {
        var decoder = await BitmapDecoder.CreateAsync(s);
        using var sb = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        using var outS = new InMemoryRandomAccessStream();
        var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outS);
        enc.SetSoftwareBitmap(sb);
        await enc.FlushAsync();
        outS.Seek(0);
        using var ms = new MemoryStream();
        await outS.AsStreamForRead().CopyToAsync(ms);
        return ms.ToArray();
    }

    public static async Task CopyImage(string path)
    {
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        var dp = new DataPackage();
        dp.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
        dp.SetStorageItems([file]);
        Clipboard.SetContent(dp);
        Clipboard.Flush();
    }

    public static void CopyText(string text)
    {
        var dp = new DataPackage();
        dp.SetText(text);
        Clipboard.SetContent(dp);
    }

    public static async Task<string?> GetText()
    {
        var view = Clipboard.GetContent();
        return view.Contains(StandardDataFormats.Text) ? await view.GetTextAsync() : null;
    }
}

public sealed class DropPayload
{
    public List<string> Paths { get; } = new();
    public string? Url { get; set; }
    public byte[]? Bitmap { get; set; }
    public bool IsEmpty => Paths.Count == 0 && Url == null && Bitmap == null;
}

public static class DropHelper
{
    public static void Enable(UIElement el, string caption, Func<DropPayload, Task> handler)
    {
        el.AllowDrop = true;
        el.DragOver += (_, e) =>
        {
            var v = e.DataView;
            if (v.Contains(StandardDataFormats.StorageItems) || v.Contains(StandardDataFormats.WebLink) ||
                v.Contains(StandardDataFormats.Uri) || v.Contains(StandardDataFormats.Text) || v.Contains(StandardDataFormats.Bitmap))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                e.DragUIOverride.Caption = caption;
                e.DragUIOverride.IsCaptionVisible = true;
                e.Handled = true;
            }
        };
        el.Drop += async (_, e) =>
        {
            e.Handled = true;
            var def = e.GetDeferral();
            DropPayload p;
            try
            {
                p = await Read(e.DataView);
            }
            catch (Exception ex)
            {
                Notify.Error(ex, "無法讀取拖放的內容");
                return;
            }
            finally
            {
                def.Complete();
            }
            if (p.IsEmpty) return;
            try { await handler(p); }
            catch (Exception ex) { Notify.Error(ex); }
        };
    }

    private static async Task<DropPayload> Read(DataPackageView v)
    {
        var p = new DropPayload();
        if (v.Contains(StandardDataFormats.StorageItems))
        {
            foreach (var i in await v.GetStorageItemsAsync())
                if (!string.IsNullOrEmpty(i.Path)) p.Paths.Add(i.Path);
        }
        if (v.Contains(StandardDataFormats.WebLink)) p.Url = (await v.GetWebLinkAsync())?.ToString();
        else if (v.Contains(StandardDataFormats.Uri)) p.Url = (await v.GetUriAsync())?.ToString();
        else if (v.Contains(StandardDataFormats.Text))
        {
            var t = (await v.GetTextAsync()).Trim();
            if (t.StartsWith("http", StringComparison.OrdinalIgnoreCase)) p.Url = t.Split('\n')[0].Trim();
        }
        if (p.Paths.Count == 0 && v.Contains(StandardDataFormats.Bitmap))
        {
            var r = await v.GetBitmapAsync();
            using var s = await r.OpenReadAsync();
            p.Bitmap = await ClipboardHelper.ToPng(s);
        }
        return p;
    }

    public static Border Zone(string text)
    {
        var b = new Border
        {
            BorderBrush = Ui.Res("AccentFillColorDefaultBrush"),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 10, 16, 10),
            Child = Ui.Row(10, Ui.Icon(Glyph.Download, 18), Ui.Text(text, 14, false, true)),
        };
        return b;
    }
}
