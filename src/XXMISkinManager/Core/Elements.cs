using System.Text.Json.Nodes;

namespace XXMISkinManager.Core;

public class ElementDef
{
    public string Name { get; set; } = "";

    public string? Icon { get; set; }

    public string? Color { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Undefined { get; set; }
}

public class ElementStore
{
    public List<ElementDef> Elements { get; set; } = new();
}

public static class ElementService
{
    public static string Dir(GameConfig g) => Path.Combine(AppPaths.GameDir(g.Id), "Elements");
    private static string FilePath(GameConfig g) => Path.Combine(AppPaths.GameDir(g.Id), "elements.json");

    public static ElementStore Load(GameConfig g) => JsonUtil.Load<ElementStore>(FilePath(g));
    public static void Save(GameConfig g, ElementStore s) => JsonUtil.Save(FilePath(g), s);

    public static List<ElementDef> All(GameConfig g, IEnumerable<CharacterEntry> chars)
    {
        var list = Load(g).Elements.Where(e => !string.IsNullOrWhiteSpace(e.Name)).ToList();
        var known = list.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in chars.Select(c => c.Meta.Element?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(n => n, StringComparer.CurrentCulture))
        {
            if (known.Add(name!)) list.Add(new ElementDef { Name = name!, Undefined = true });
        }
        return list;
    }

    public static ElementDef? Find(List<ElementDef> all, string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : all.FirstOrDefault(e => Names.SameText(e.Name, name.Trim()));

    public static string? IconPath(GameConfig g, ElementDef? e)
    {
        if (e?.Icon == null) return null;
        var p = Path.Combine(Dir(g), e.Icon);
        return File.Exists(p) ? p : null;
    }

    public static string SaveIcon(GameConfig g, string elementName, byte[] data, string ext)
    {
        ext = ext.ToLowerInvariant();
        if (!FileOps.ImageExt.Contains(ext)) ext = ".png";
        var dir = Dir(g);
        Directory.CreateDirectory(dir);
        var baseName = SafeFile(elementName);
        foreach (var e in FileOps.ImageExt)
        {
            var old = Path.Combine(dir, baseName + e);
            if (File.Exists(old)) File.Delete(old);
        }
        var file = baseName + ext;
        File.WriteAllBytes(Path.Combine(dir, file), data);
        return file;
    }

    private static string SafeFile(string name)
    {
        try { return Names.Safe(name); }
        catch { return "element_" + Math.Abs(name.GetHashCode()); }
    }

    public static int RenameInCharacters(Library lib, string oldName, string? newName)
    {
        var n = 0;
        foreach (var c in lib.Characters.Where(c => !c.IsLoose && Names.SameText(c.Meta.Element?.Trim(), oldName)))
        {
            c.Meta.Element = string.IsNullOrWhiteSpace(newName) ? null : newName.Trim();
            lib.SaveMeta(c);
            n++;
        }
        return n;
    }

    public static int ImportFromJasm(GameConfig g, string assetsDir, string language, bool overwriteIcons)
    {
        var path = Path.Combine(assetsDir, "elements.json");
        if (!File.Exists(path)) throw new UserError("在這個資料夾找不到 elements.json：" + assetsDir);
        var items = (JsonUtil.ParseOrNull(File.ReadAllText(path)) as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        var localized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (language == "zh-cn")
        {
            var lp = Path.Combine(assetsDir, "Languages", "zh-cn", "elements.json");
            if (File.Exists(lp) && JsonUtil.ParseOrNull(File.ReadAllText(lp)) is JsonArray la)
                foreach (var e in la.OfType<JsonObject>())
                    if (e.Str("InternalName") is { } k && e.Str("DisplayName") is { } v) localized[k] = v;
        }
        var images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var imgRoot = Path.Combine(assetsDir, "Images");
        if (Directory.Exists(imgRoot))
            foreach (var f in Directory.EnumerateFiles(imgRoot, "*", SearchOption.AllDirectories))
                images.TryAdd(Path.GetFileName(f), f);

        var store = Load(g);
        var n = 0;
        foreach (var e in items)
        {
            var internalName = e.Str("InternalName");
            if (string.IsNullOrWhiteSpace(internalName) || Names.SameText(internalName, "None")) continue;
            var name = localized.GetValueOrDefault(internalName) ?? e.Str("DisplayName") ?? internalName;
            var def = store.Elements.FirstOrDefault(x => Names.SameText(x.Name, name) || Names.SameText(x.Name, internalName));
            if (def == null)
            {
                def = new ElementDef { Name = name };
                store.Elements.Add(def);
            }
            var img = e.Str("Image");
            if (img != null && images.TryGetValue(img, out var src) && (overwriteIcons || def.Icon == null))
                def.Icon = SaveIcon(g, def.Name, File.ReadAllBytes(src), Path.GetExtension(src));
            n++;
        }
        Save(g, store);
        return n;
    }

    public static (byte R, byte G, byte B) AutoColor(ElementDef e)
    {
        if (e.Color is { Length: 7 } c && c[0] == '#')
        {
            try
            {
                return (Convert.ToByte(c[1..3], 16), Convert.ToByte(c[3..5], 16), Convert.ToByte(c[5..7], 16));
            }
            catch { }
        }
        (byte, byte, byte)[] palette =
        [
            (0xE5, 0x5B, 0x4D), (0x3B, 0x8E, 0xEA), (0x3E, 0xB4, 0x89), (0xA3, 0x6B, 0xE8), (0xE8, 0xA1, 0x3B),
            (0x5B, 0xC0, 0xDE), (0xD9, 0x6B, 0xB0), (0x8A, 0x9A, 0x5B), (0x9B, 0x7B, 0x5E), (0x6B, 0x7B, 0xD9),
        ];
        var h = 0;
        foreach (var ch in e.Name) h = unchecked(h * 31 + ch);
        return palette[Math.Abs(h % palette.Length)];
    }
}
