using System.Diagnostics;
using System.Text;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace XXMISkinManager.Core;

public static class Archive
{
    public static readonly string[] Extensions = [".zip", ".rar", ".7z"];

    static Archive()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static bool IsArchive(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static Encoding Strict(int cp) =>
        Encoding.GetEncoding(cp, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    private static string Decode(byte[] bytes, int index, int count)
    {
        try { return StrictUtf8.GetString(bytes, index, count); }
        catch { }
        var order = Settings.Current.ZipEncoding switch
        {
            "big5" => new[] { 950, 936 },
            _ => new[] { 936, 950 },
        };
        foreach (var cp in order)
        {
            try { return Strict(cp).GetString(bytes, index, count); }
            catch { }
        }
        return Encoding.GetEncoding(437).GetString(bytes, index, count);
    }

    public static void Extract(string archive, string dest)
    {
        Directory.CreateDirectory(dest);
        try
        {
            var ro = new ReaderOptions { ArchiveEncoding = new ArchiveEncoding { CustomDecoder = (b, i, c, _) => Decode(b, i, c) } };
            var eo = new ExtractionOptions { ExtractFullPath = true, Overwrite = true };
            using var arc = ArchiveFactory.OpenArchive(archive, ro);
            if (arc.IsSolid || arc.Type == ArchiveType.SevenZip)
            {
                using var reader = arc.ExtractAllEntries();
                while (reader.MoveToNextEntry())
                    if (!reader.Entry.IsDirectory) reader.WriteEntryToDirectory(dest, eo);
            }
            else
            {
                foreach (var e in arc.Entries.Where(e => !e.IsDirectory))
                    e.WriteToDirectory(dest, eo);
            }
        }
        catch (Exception e) when (e is not UserError)
        {
            Log.Warn($"SharpCompress 解壓 {archive} 失敗：{e.Message}");
            if (!TrySevenZip(archive, dest))
            {
                var msg = e.Message.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                          e.Message.Contains("encrypt", StringComparison.OrdinalIgnoreCase)
                    ? "這個壓縮檔有密碼，請先用其他程式解壓縮後，再把資料夾拖進來。"
                    : "解壓縮失敗（檔案可能損毀或格式不支援）：" + e.Message;
                throw new UserError(msg);
            }
        }
    }

    private static bool TrySevenZip(string archive, string dest)
    {
        var exe = new[]
        {
            Path.Combine(AppPaths.ExeDir, "tools", "7z.exe"),
            @"C:\Program Files\7-Zip\7z.exe",
            @"C:\Program Files (x86)\7-Zip\7z.exe",
        }.FirstOrDefault(p => File.Exists(p));
        if (exe == null) return false;
        try
        {
            var psi = new ProcessStartInfo(exe, $"x \"{archive}\" \"-o{dest}\" -y")
            {
                CreateNoWindow = true, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch { return false; }
    }
}

public sealed class InstallSource : IDisposable
{
    public string Origin { get; private init; } = "";
    public string Root { get; private init; } = "";
    public bool IsTemp { get; private init; }
    public string SuggestedName { get; private init; } = "";

    public static InstallSource Prepare(string path)
    {
        if (Directory.Exists(path))
            return new InstallSource { Origin = path, Root = path, SuggestedName = Path.GetFileName(path.TrimEnd('\\', '/')) };
        if (!File.Exists(path)) throw new UserError("找不到檔案：" + path);
        if (!Archive.IsArchive(path)) throw new UserError("只支援 zip / rar / 7z 壓縮檔或資料夾");
        var tmp = Path.Combine(AppPaths.ExtractTemp, Guid.NewGuid().ToString("N"));
        try
        {
            Archive.Extract(path, tmp);
        }
        catch
        {
            try { Directory.Delete(tmp, true); } catch { }
            throw;
        }
        return new InstallSource { Origin = path, Root = tmp, IsTemp = true, SuggestedName = Path.GetFileNameWithoutExtension(path) };
    }

    public void Dispose()
    {
        if (!IsTemp) return;
        try { Directory.Delete(Root, true); } catch { }
    }

    public static void CleanupTemp()
    {
        try { if (Directory.Exists(AppPaths.ExtractTemp)) Directory.Delete(AppPaths.ExtractTemp, true); }
        catch { }
    }
}

public static class ModDetector
{
    private static readonly string[] ScriptNames = ["Script.ini", "merged.ini", "mod.ini"];

    private static int Depth(string root, string d) =>
        Path.GetRelativePath(root, d) == "." ? 0 : Path.GetRelativePath(root, d).Split('\\', '/').Length;

    private static List<string> AllDirs(string root)
    {
        var res = new List<string> { root };
        try { res.AddRange(Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)); }
        catch { }
        return res.Where(d => !Path.GetFileName(d).Equals("ShaderFixes", StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static string CommonAncestor(string root, List<string> dirs)
    {
        var parts = dirs.Select(d => Path.GetRelativePath(root, d).Split('\\', '/')).ToList();
        var common = new List<string>();
        for (var i = 0; ; i++)
        {
            if (parts.Any(p => p.Length <= i || p[i] == ".")) break;
            var s = parts[0][i];
            if (parts.Any(p => !Names.SameText(p[i], s))) break;
            common.Add(s);
        }
        return common.Count == 0 ? root : Path.Combine(root, Path.Combine(common.ToArray()));
    }

    public static string DetectRoot(string root)
    {
        var dirs = AllDirs(root);
        Func<string, bool>[] rules =
        [
            d => File.Exists(Path.Combine(d, ModConfig.FileName)),
            d => ScriptNames.Any(n => File.Exists(Path.Combine(d, n))),
            d => SafeAny(d, "*.ini"),
        ];
        foreach (var rule in rules)
        {
            var hits = dirs.Where(rule).ToList();
            if (hits.Count == 0) continue;
            var min = hits.Min(d => Depth(root, d));
            var top = hits.Where(d => Depth(root, d) == min).ToList();
            return top.Count == 1 ? top[0] : CommonAncestor(root, top);
        }
        var cur = root;
        while (true)
        {
            string[] subs, files;
            try
            {
                subs = Directory.GetDirectories(cur);
                files = Directory.GetFiles(cur);
            }
            catch { return cur; }
            if (subs.Length == 1 && files.Length == 0) cur = subs[0];
            else return cur;
        }
    }

    private static bool SafeAny(string d, string pattern)
    {
        try { return Directory.EnumerateFiles(d, pattern).Any(); }
        catch { return false; }
    }

    public static string? DetectShaderFixes(string root)
    {
        try
        {
            return Directory.EnumerateDirectories(root, "ShaderFixes", SearchOption.AllDirectories)
                .FirstOrDefault(d => SafeAny(d, "*"));
        }
        catch { return null; }
    }

    public static string? DetectImage(string modRoot, string sourceRoot)
    {
        var c = Library.FindCover(modRoot);
        if (c != null) return c;
        try
        {
            return Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories).FirstOrDefault(FileOps.IsImage);
        }
        catch { return null; }
    }
}

public enum DuplicateMode { RenameNew, Overwrite, RenameOld }

public sealed class InstallOptions
{
    public required CharacterEntry Target { get; set; }
    public required string ModRoot { get; set; }
    public required string FolderName { get; set; }
    public string? CustomName { get; set; }
    public string? Author { get; set; }
    public string? Version { get; set; }
    public string? Url { get; set; }
    public string? Note { get; set; }
    public string? Skin { get; set; }

    public string? ImageFile { get; set; }
    public byte[]? ImageBytes { get; set; }
    public string ImageExt { get; set; } = ".png";

    public string? ShaderFixes { get; set; }
    public DuplicateMode Duplicate { get; set; } = DuplicateMode.RenameNew;
    public bool Enable { get; set; } = true;
    public bool DisableOthers { get; set; }

    public bool ReplaceDuplicateInPresets { get; set; } = true;

    public ModEntry? UpdateOf { get; set; }
    public bool DeleteUpdatedMod { get; set; }
}

public static class Installer
{
    public static ModEntry? FindDuplicate(CharacterEntry target, string folderName)
    {
        string plain;
        try { plain = Names.Safe(folderName); }
        catch { return null; }
        return target.Mods.FirstOrDefault(m => Names.SameText(m.PlainName, plain));
    }

    public static ModEntry Install(Library lib, PresetService presets, GameConfig game, InstallOptions o)
    {
        if (o.Target.IsLoose) throw new UserError("請選擇要安裝到哪個角色");
        if (!Directory.Exists(o.ModRoot)) throw new UserError("找不到 mod 根目錄");
        var parent = o.Target.FullPath;
        Directory.CreateDirectory(parent);
        var plain = Names.Safe(o.FolderName);

        Guid oldId = Guid.Empty;
        string? oldPath = null;
        Dictionary<string, string>? oldPrefs = null;
        var dup = FindDuplicate(o.Target, plain);
        if (dup != null)
        {
            switch (o.Duplicate)
            {
                case DuplicateMode.Overwrite:
                    oldId = dup.Config.Id;
                    oldPath = dup.FullPath;
                    oldPrefs = dup.Config.Preferences;
                    lib.Delete(dup);
                    break;
                case DuplicateMode.RenameOld:
                    var oldName = Path.GetFileName(FileOps.UniqueDir(parent, plain + "_old"));
                    lib.RenameFolder(dup, oldName);
                    break;
                default:
                    plain = Path.GetFileName(FileOps.UniqueDir(parent, plain));
                    break;
            }
        }

        var dest = Path.Combine(parent, o.Enable ? plain : Library.DIS + plain);
        FileOps.CopyDir(o.ModRoot, dest);

        if (o.ShaderFixes != null && Directory.Exists(o.ShaderFixes) && !string.IsNullOrWhiteSpace(game.ImporterRoot))
        {
            var sf = Path.Combine(game.ImporterRoot, "ShaderFixes");
            FileOps.CopyDir(o.ShaderFixes, sf, overwrite: false);
        }

        var cfg = ModConfig.Load(dest);
        if (cfg.Id == Guid.Empty || (cfg.Id != oldId && lib.FindMod(cfg.Id) != null)) cfg.Id = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(o.CustomName)) cfg.CustomName = o.CustomName;
        if (!string.IsNullOrWhiteSpace(o.Author)) cfg.Author = o.Author;
        if (!string.IsNullOrWhiteSpace(o.Version)) cfg.Version = o.Version;
        if (!string.IsNullOrWhiteSpace(o.Url)) cfg.ModUrl = o.Url;
        if (!string.IsNullOrWhiteSpace(o.Note)) cfg.Description = o.Note;
        if (!string.IsNullOrWhiteSpace(o.Skin)) cfg.CharacterSkinOverride = o.Skin;
        cfg.DateAdded = DateTime.Now;
        cfg.LastChecked = DateTime.Now;

        byte[]? img = o.ImageBytes;
        var ext = o.ImageExt;
        if (img == null && o.ImageFile != null && File.Exists(o.ImageFile))
        {
            img = File.ReadAllBytes(o.ImageFile);
            ext = Path.GetExtension(o.ImageFile);
        }
        if (img != null)
        {
            var p = Library.SaveImage(dest, ModConfig.CoverName, img, ext);
            cfg.SetImageRelative(p);
        }

        var update = o.UpdateOf;
        if (update != null)
        {
            oldId = update.Config.Id;
            oldPath = update.FullPath;
            oldPrefs = update.Config.Preferences;
        }
        if (oldPrefs is { Count: > 0 } && cfg.Preferences.Count == 0) cfg.Preferences = oldPrefs;
        cfg.Save();

        if (update != null && o.DeleteUpdatedMod && Directory.Exists(update.FullPath))
        {
            try { lib.Delete(update); }
            catch (Exception e) { Log.Warn("刪除舊版 mod 失敗：" + e.Message); }
        }

        var fresh = lib.Rescan(o.Target.Key) ?? throw new UserError("安裝後找不到角色資料夾");
        var mod = fresh.Mods.FirstOrDefault(m => Names.SameText(m.PlainName, plain))
                  ?? throw new UserError("安裝後找不到 mod 資料夾");

        if (oldPath != null && (update != null || o.ReplaceDuplicateInPresets))
            presets.ReplaceInAll(oldId, oldPath, mod);

        if (o.Enable && o.DisableOthers)
        {
            foreach (var m in fresh.Mods.Where(m => m != mod && m.Enabled && Names.SameText(m.Skin, mod.Skin)).ToList())
                lib.SetEnabled(m, false);
        }
        Log.Info($"已安裝 mod：{mod.FullPath}");
        return mod;
    }
}
