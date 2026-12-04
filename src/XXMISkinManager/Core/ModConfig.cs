using System.Globalization;
using System.Text.Json.Nodes;

namespace XXMISkinManager.Core;

public sealed class ModConfig
{
    public const string FileName = ".JASM_ModConfig.json";
    public const string CoverName = ".JASM_Cover";

    private readonly JsonObject _j;
    public string ModDir { get; private set; }
    public bool Exists { get; private set; }

    private ModConfig(string modDir, JsonObject j, bool exists)
    {
        ModDir = modDir;
        _j = j;
        Exists = exists;
    }

    public static ModConfig Load(string modDir)
    {
        var p = Path.Combine(modDir, FileName);
        var exists = File.Exists(p);
        return new ModConfig(modDir, exists ? JsonUtil.ReadObject(p) : new JsonObject(), exists);
    }

    public void Relocate(string newDir) => ModDir = newDir;

    private string? Get(string k) => _j.Str(k);

    private void Set(string k, string? v)
    {
        if (v == null) _j.Remove(k);
        else _j[k] = v;
    }

    public Guid Id
    {
        get => Guid.TryParse(Get("Id"), out var g) ? g : Guid.Empty;
        set => Set("Id", value.ToString());
    }

    public string? CustomName { get => Empty(Get("CustomName")); set => Set("CustomName", Empty(value)); }
    public string? Author { get => Empty(Get("Author")); set => Set("Author", Empty(value)); }
    public string? Version { get => Empty(Get("Version")); set => Set("Version", Empty(value)); }
    public string? ModUrl { get => Empty(Get("ModUrl")); set => Set("ModUrl", Empty(value)); }

    public string? Description { get => Empty(Get("Description")); set => Set("Description", Empty(value)); }

    public string? CharacterSkinOverride { get => Empty(Get("CharacterSkinOverride")); set => Set("CharacterSkinOverride", Empty(value)); }

    private static string? Empty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public string? ImagePathRaw { get => Get("ImagePath"); set => Set("ImagePath", value); }

    public string? ImageFullPath => ResolvePath(ImagePathRaw);

    public bool IgnoreIni => _j.ContainsKey("MergedIniPath") && Get("MergedIniPath") == "";

    public string? IniFullPath => string.IsNullOrEmpty(Get("MergedIniPath")) ? null : ResolvePath(Get("MergedIniPath"));

    public void SetIni(string? fullPath, bool ignore)
    {
        if (ignore) _j["MergedIniPath"] = "";
        else if (fullPath == null) _j.Remove("MergedIniPath");
        else _j["MergedIniPath"] = ToRelative(fullPath);
    }

    private string? ResolvePath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try
        {
            if (Uri.TryCreate(raw, UriKind.Absolute, out var u) && u.IsFile) raw = u.LocalPath;
            var p = Path.IsPathRooted(raw) ? raw : Path.Combine(ModDir, raw);
            if (!File.Exists(p))
            {
                var alt = Path.Combine(ModDir, Path.GetFileName(raw));
                if (File.Exists(alt)) return alt;
            }
            return File.Exists(p) ? p : null;
        }
        catch { return null; }
    }

    private string ToRelative(string fullPath)
    {
        try
        {
            if (FileOps.IsInside(fullPath, ModDir)) return Path.GetRelativePath(ModDir, fullPath);
        }
        catch { }
        return fullPath;
    }

    public void SetImageRelative(string? fullPath) => ImagePathRaw = fullPath == null ? null : ToRelative(fullPath);

    public DateTime? DateAdded { get => ParseDate(Get("DateAdded")); set => Set("DateAdded", value?.ToString("o")); }
    public DateTime? LastChecked { get => ParseDate(Get("LastChecked")); set => Set("LastChecked", value?.ToString("o")); }

    private static DateTime? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out var d)) return d;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
        foreach (var c in new[] { "en-US", "en-GB", "zh-TW", "zh-CN", "ru-RU", "de-DE" })
        {
            try
            {
                if (DateTime.TryParse(s, CultureInfo.GetCultureInfo(c), DateTimeStyles.None, out d)) return d;
            }
            catch { }
        }
        return null;
    }

    public Dictionary<string, string> Preferences
    {
        get
        {
            var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (_j["Preferences"] is JsonObject o)
                foreach (var (k, v) in o)
                    if (v != null) res[k] = v.ToString();
            return res;
        }
        set
        {
            if (value.Count == 0) { _j.Remove("Preferences"); return; }
            var o = new JsonObject();
            foreach (var (k, v) in value) o[k] = v;
            _j["Preferences"] = o;
        }
    }

    public Guid EnsureId()
    {
        var changed = false;
        if (Id == Guid.Empty) { Id = Guid.NewGuid(); changed = true; }
        if (DateAdded == null)
        {
            DateAdded = SafeCreationTime(ModDir);
            changed = true;
        }
        if (changed) Save();
        return Id;
    }

    public static DateTime SafeCreationTime(string dir)
    {
        try { return Directory.GetCreationTime(dir); }
        catch { return DateTime.Now; }
    }

    public void Save()
    {
        if (!_j.ContainsKey("Id")) Id = Guid.NewGuid();
        JsonUtil.WriteObject(Path.Combine(ModDir, FileName), _j);
        Exists = true;
    }
}

public sealed class ModExtras
{
    public const string FileName = ".xsm_mod.json";
    private readonly JsonObject _j;
    private string _dir;

    private ModExtras(string dir, JsonObject j)
    {
        _dir = dir;
        _j = j;
    }

    public static ModExtras Load(string modDir) => new(modDir, JsonUtil.ReadObject(Path.Combine(modDir, FileName)));

    public Dictionary<string, string> KeyNotes
    {
        get
        {
            var res = new Dictionary<string, string>();
            if (_j["KeyNotes"] is JsonObject o)
                foreach (var (k, v) in o)
                    if (v != null) res[k] = v.ToString();
            return res;
        }
        set
        {
            var o = new JsonObject();
            foreach (var (k, v) in value) o[k] = v;
            _j["KeyNotes"] = o;
        }
    }

    public void Save() => JsonUtil.WriteObject(Path.Combine(_dir, FileName), _j);
}

public class CharacterMeta
{
    public const string FileName = ".xsm_character.json";
    public const string AvatarName = ".xsm_avatar";

    public string? DisplayName { get; set; }
    public List<string> Keys { get; set; } = new();
    public string? Element { get; set; }
    public int? Rarity { get; set; }
    public string? ReleaseDate { get; set; }
    public bool IsMultiMod { get; set; }
    public bool IsDisabled { get; set; }
    public bool SingleSelect { get; set; }
    public List<string> Skins { get; set; } = new();

    public static CharacterMeta Load(string charDir)
    {
        var p = Path.Combine(charDir, FileName);
        return File.Exists(p) ? JsonUtil.Load<CharacterMeta>(p) : new CharacterMeta();
    }

    public void Save(string charDir) => JsonUtil.Save(Path.Combine(charDir, FileName), this);

    public DateTime? ReleaseDateValue =>
        DateTime.TryParse(ReleaseDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
