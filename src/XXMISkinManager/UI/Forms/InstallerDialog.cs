using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using XXMISkinManager.Core;

namespace XXMISkinManager.UI.Forms;

public sealed class GbContext
{
    public string? Url { get; set; }
    public string? Name { get; set; }
    public string? Author { get; set; }
    public string? Version { get; set; }
    public byte[]? Image { get; set; }
    public string ImageExt { get; set; } = ".jpg";
    public ModEntry? UpdateOf { get; set; }
}

public static class InstallerDialog
{
    private sealed record Node(string Path, bool IsDir, string Name)
    {
        public override string ToString() => IsDir ? "📁 " + Name : Name;
    }

    public static async Task<ModEntry?> RunAsync(string sourcePath, CharacterEntry? target, GbContext? gb = null)
    {
        var lib = AppState.RequireLib;
        var game = Settings.RequireGame;
        var src = await MainWindow.Current.RunBusy("準備中（解壓縮）…", () => Task.Run(() => InstallSource.Prepare(sourcePath)));
        try
        {
            return await Show(lib, game, src, target, gb);
        }
        finally
        {
            src.Dispose();
        }
    }

    private static string Rel(InstallSource src, string p)
    {
        var r = Path.GetRelativePath(src.Root, p);
        return r == "." ? "（最上層）" : r;
    }

    private static async Task<ModEntry?> Show(Library lib, GameConfig game, InstallSource src, CharacterEntry? target, GbContext? gb)
    {
        var modRoot = ModDetector.DetectRoot(src.Root);
        var shader = ModDetector.DetectShaderFixes(src.Root);
        string? imageFile = ModDetector.DetectImage(modRoot, src.Root);
        byte[]? imageBytes = null;
        var imageExt = ".png";
        if (imageFile == null && gb?.Image != null)
        {
            imageBytes = gb.Image;
            imageExt = gb.ImageExt;
        }

        var targets = ModActions.Targets();
        if (targets.Count == 0) throw new UserError("還沒有任何角色資料夾，請先到「角色管理」新增角色");
        var guess = target ?? gb?.UpdateOf?.Owner ?? lib.Guess(src.SuggestedName, gb?.Name, Path.GetFileName(modRoot));
        if (guess is { IsLoose: true }) guess = null;

        var tree = new TreeView { SelectionMode = TreeViewSelectionMode.Single, Height = 430 };
        var count = 0;
        TreeViewNode Build(string dir, int depth)
        {
            var n = new TreeViewNode { Content = new Node(dir, true, Path.GetFileName(dir)), IsExpanded = depth < 2 };
            try
            {
                foreach (var d in Directory.EnumerateDirectories(dir).OrderBy(x => x))
                {
                    if (++count > 3000) break;
                    n.Children.Add(Build(d, depth + 1));
                }
                foreach (var f in Directory.EnumerateFiles(dir).OrderBy(x => x))
                {
                    if (++count > 3000) break;
                    n.Children.Add(new TreeViewNode { Content = new Node(f, false, Path.GetFileName(f)) });
                }
            }
            catch { }
            return n;
        }
        var rootNode = Build(src.Root, 0);
        rootNode.Content = new Node(src.Root, true, Path.GetFileName(src.Origin));
        rootNode.IsExpanded = true;
        tree.RootNodes.Add(rootNode);

        var rootLabel = Ui.Text("", 13, false, false, true);
        var shaderLabel = Ui.Text("", 13, false, false, true);
        void UpdateLabels()
        {
            rootLabel.Text = "mod 根目錄：" + Rel(src, modRoot);
            shaderLabel.Text = "ShaderFixes：" + (shader == null ? "（沒有）" : Rel(src, shader));
        }
        UpdateLabels();

        Node? Selected() => tree.SelectedNode?.Content as Node;

        var preview = new Image { Stretch = Stretch.UniformToFill };
        var previewBox = new Border
        {
            Width = 320, Height = 180, CornerRadius = new CornerRadius(8),
            Background = Ui.Res("ControlFillColorDefaultBrush"), Child = preview,
        };
        async void ShowPreview()
        {
            if (imageBytes != null) preview.Source = await Images.FromBytes(imageBytes, 640);
            else if (imageFile != null) preview.Source = await Images.Load(imageFile, 640);
            else preview.Source = null;
        }
        ShowPreview();

        var setRoot = Ui.Btn("設為 mod 根目錄", Glyph.Folder, () =>
        {
            var s = Selected();
            if (s is { IsDir: true }) { modRoot = s.Path; UpdateLabels(); }
        });
        var setShader = Ui.Btn("設為 ShaderFixes", null, () =>
        {
            var s = Selected();
            if (s is { IsDir: true }) { shader = s.Path; UpdateLabels(); }
        });
        var clearShader = Ui.Btn("不要 ShaderFixes", null, () => { shader = null; UpdateLabels(); });
        var setImg = Ui.Btn("設為預覽圖", Glyph.Picture, () =>
        {
            var s = Selected();
            if (s is { IsDir: false } && FileOps.IsImage(s.Path))
            {
                imageFile = s.Path;
                imageBytes = null;
                ShowPreview();
            }
        });
        var openSrc = Ui.Btn("開啟", Glyph.Folder, () => Ui.Safe(() => ModActions.OpenFolder(src.Root)), "在檔案總管開啟解壓縮後的資料夾");

        var left = Ui.Col(8,
            Ui.Text("檔案結構（選取資料夾後可以手動指定）", 13, true),
            new Border
            {
                Child = tree, BorderBrush = Ui.Res("CardStrokeColorDefaultBrush"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
            },
            rootLabel, shaderLabel,
            Ui.Row(6, setRoot, setImg), Ui.Row(6, setShader, clearShader, openSrc));
        left.Width = 380;

        var targetBox = Ui.Combo("安裝到哪個角色", targets.Select(ModActions.CharLabel), 0, 300);
        targetBox.SelectedIndex = guess == null ? -1 : targets.FindIndex(t => t.Key == guess.Key);
        targetBox.PlaceholderText = "請選擇角色";
        var skinBox = Ui.Combo("造型", ["（預設造型）"], 0, 160);
        var folderBox = Ui.Box("資料夾名稱", SafeName(gb?.Name ?? src.SuggestedName));
        var nameBox = Ui.Box("顯示名稱（選填）", gb?.Name ?? "");
        var urlBox = Ui.Box("Mod 網址（選填）", gb?.Url ?? "", "https://gamebanana.com/mods/…");
        var authorBox = Ui.Box("作者（選填）", gb?.Author ?? "");
        var noteBox = Ui.Box("備註（選填）", "");
        var version = gb?.Version;

        var fetch = Ui.Btn("從網址取得資訊", Glyph.Download, () => Ui.Safe(async () =>
        {
            var id = GameBanana.ParseModId(urlBox.Text) ?? throw new UserError("請先貼上 GameBanana mod 網址");
            var p = await GameBanana.GetProfile(id);
            urlBox.Text = p.Url;
            if (!string.IsNullOrWhiteSpace(p.Name)) nameBox.Text = p.Name;
            if (!string.IsNullOrWhiteSpace(p.Author)) authorBox.Text = p.Author;
            version = p.Version ?? version;
            if (imageFile == null && p.Images.Count > 0)
            {
                var data = await GameBanana.DownloadImage(p.Images[0]);
                if (data != null)
                {
                    imageBytes = data;
                    imageExt = Path.GetExtension(p.Images[0]);
                    ShowPreview();
                }
            }
            if (targetBox.SelectedIndex < 0)
            {
                var g = lib.Guess(p.Name, p.Category, p.SuperCategory);
                if (g != null) targetBox.SelectedIndex = targets.FindIndex(t => t.Key == g.Key);
            }
        }), "（只支援 GameBanana）自動填入名稱、作者、預覽圖");

        var pickImg = Ui.Btn("選擇圖片…", Glyph.Picture, () =>
        {
            var f = Picker.File("選擇預覽圖", Picker.Images);
            if (f == null) return;
            imageFile = f;
            imageBytes = null;
            ShowPreview();
        });
        var pasteImg = Ui.Btn("貼上", Glyph.Paste, () => Ui.Safe(async () =>
        {
            var img = await ClipboardHelper.GetImage() ?? throw new UserError("剪貼簿裡沒有圖片");
            imageBytes = img.Data;
            imageExt = img.Ext;
            imageFile = null;
            ShowPreview();
        }));
        var clearImg = Ui.Btn("清除", Glyph.Clear, () =>
        {
            imageFile = null;
            imageBytes = null;
            ShowPreview();
        });

        var dupBar = new InfoBar { Severity = InfoBarSeverity.Warning, IsClosable = false, Title = "已經有同名的 mod" };
        var dupMode = new RadioButtons { Header = "要怎麼處理？" };
        dupMode.Items.Add("把新的改名後安裝");
        dupMode.Items.Add("覆蓋舊的（舊的移到垃圾桶）");
        dupMode.Items.Add("把舊的改名，新的用這個名稱");
        dupMode.SelectedIndex = 0;
        var dupPresets = Ui.Check("在預設組合中以新 mod 取代舊 mod", true);
        var dupPanel = Ui.Col(6, dupBar, dupMode, dupPresets);

        var enableBox = Ui.Check("安裝後啟用", true);
        var exclusiveBox = Ui.Check("停用同角色（同造型）的其他 mod", false);
        var updatePresets = Ui.Check("", true);
        var deleteOld = Ui.Check("把舊版移到垃圾桶", true);
        var updatePanel = new StackPanel { Spacing = 4 };
        if (gb?.UpdateOf != null)
        {
            updatePresets.Content = $"這是「{gb.UpdateOf.DisplayName}」的更新：預設組合改用新版，並沿用按鍵狀態";
            updatePanel.Children.Add(updatePresets);
            updatePanel.Children.Add(deleteOld);
            exclusiveBox.IsChecked = gb.UpdateOf.Enabled;
        }

        CharacterEntry? CurrentTarget() => targetBox.SelectedIndex >= 0 ? targets[targetBox.SelectedIndex] : null;

        void UpdateTarget()
        {
            var t = CurrentTarget();
            skinBox.Items.Clear();
            skinBox.Items.Add("（預設造型）");
            if (t != null) foreach (var s in t.Meta.Skins) skinBox.Items.Add(s);
            skinBox.SelectedIndex = 0;
            if (gb?.UpdateOf is { } up && t != null && up.Skin.Length > 0)
            {
                var i = t.Meta.Skins.FindIndex(s => Names.SameText(s, up.Skin));
                if (i >= 0) skinBox.SelectedIndex = i + 1;
            }
            skinBox.Visibility = t != null && t.Meta.Skins.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (t != null && t.Meta.SingleSelect && gb?.UpdateOf == null) exclusiveBox.IsChecked = true;
            UpdateDup();
        }

        void UpdateDup()
        {
            var t = CurrentTarget();
            var dup = t == null ? null : Installer.FindDuplicate(t, folderBox.Text);
            dupPanel.Visibility = dup == null ? Visibility.Collapsed : Visibility.Visible;
            if (dup != null)
            {
                dupBar.Message = $"「{t!.DisplayName}」裡已經有「{dup.PlainName}」（{(dup.Enabled ? "啟用中" : "停用")}）";
                if (gb?.UpdateOf != null && dup == gb.UpdateOf) dupMode.SelectedIndex = 1;
            }
        }

        targetBox.SelectionChanged += (_, _) => UpdateTarget();
        folderBox.TextChanged += (_, _) => UpdateDup();
        UpdateTarget();

        var right = Ui.Col(10,
            previewBox, Ui.Row(6, pickImg, pasteImg, clearImg),
            Ui.Row(10, targetBox, skinBox),
            folderBox, nameBox,
            Ui.Grid("*,Auto", null, 8).Add(urlBox.At(0), fetch.At(1).Margin(0, 26, 0, 0)),
            Ui.Grid("*,*", null, 8).Add(authorBox.At(0), noteBox.At(1)),
            dupPanel, updatePanel, Ui.Row(16, enableBox, exclusiveBox));
        right.Width = 520;

        var content = Ui.Row(24, left, right);

        var r = await Dialogs.Show("安裝 mod：" + Path.GetFileName(src.Origin), content, "安裝", validate: () =>
        {
            if (CurrentTarget() == null) return "請選擇要安裝到哪個角色";
            try { Names.Safe(folderBox.Text); }
            catch { return "資料夾名稱無效"; }
            if (!Directory.Exists(modRoot)) return "找不到 mod 根目錄";
            return null;
        }, maxWidth: 1100);
        if (r != ContentDialogResult.Primary) return null;

        var tgt = CurrentTarget()!;
        var opt = new InstallOptions
        {
            Target = tgt,
            ModRoot = modRoot,
            FolderName = folderBox.Text.Trim(),
            CustomName = nameBox.Text,
            Author = authorBox.Text,
            Version = version,
            Url = urlBox.Text,
            Note = noteBox.Text,
            Skin = skinBox.SelectedIndex > 0 ? skinBox.SelectedItem as string : null,
            ImageFile = imageFile,
            ImageBytes = imageBytes,
            ImageExt = imageExt,
            ShaderFixes = shader,
            Duplicate = dupMode.SelectedIndex switch { 1 => DuplicateMode.Overwrite, 2 => DuplicateMode.RenameOld, _ => DuplicateMode.RenameNew },
            ReplaceDuplicateInPresets = dupPresets.IsChecked == true,
            Enable = enableBox.IsChecked == true,
            DisableOthers = exclusiveBox.IsChecked == true,
            UpdateOf = gb?.UpdateOf != null && updatePresets.IsChecked == true ? gb.UpdateOf : null,
            DeleteUpdatedMod = deleteOld.IsChecked == true,
        };
        if (opt.UpdateOf != null && opt.Duplicate == DuplicateMode.Overwrite && Installer.FindDuplicate(tgt, opt.FolderName) == opt.UpdateOf)
            opt.DeleteUpdatedMod = false;

        var presets = AppState.RequirePresets;
        var mod = await MainWindow.Current.RunBusy("安裝中…", () =>
            AppState.Mutate(l => Installer.Install(l, presets, game, opt), null));
        if (gb?.UpdateOf != null) UpdateChecker.Dismiss(game, gb.UpdateOf);
        Notify.Success("已安裝", $"{mod.DisplayName} → {tgt.DisplayName}");
        return mod;
    }

    private static string SafeName(string s)
    {
        try { return Names.Safe(s); }
        catch { return "NewMod"; }
    }
}
