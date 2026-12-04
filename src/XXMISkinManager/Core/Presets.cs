namespace XXMISkinManager.Core;

public class PresetEntry
{
    public Guid ModId { get; set; }
    public string FullPath { get; set; } = "";
    public bool IsMissing { get; set; }
    public string? CustomName { get; set; }
    public string? SourceUrl { get; set; }
    public Dictionary<string, string>? Preferences { get; set; }
    public string? AddedAt { get; set; }
}

public class PresetFile
{
    public bool IsReadOnly { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public int Index { get; set; }
    public List<PresetEntry> Mods { get; set; } = new();
}

public sealed class Preset
{
    public required string Name { get; init; }
    public required PresetFile Data { get; init; }
}

public sealed class PresetService
{
    private readonly GameConfig _game;
    private readonly Library _lib;

    public PresetService(GameConfig game, Library lib)
    {
        _game = game;
        _lib = lib;
    }

    private string Dir
    {
        get
        {
            var d = AppPaths.Presets(_game.Id);
            Directory.CreateDirectory(d);
            return d;
        }
    }

    private string PathOf(string name) => Path.Combine(Dir, Names.Safe(name) + ".json");

    public List<Preset> List()
    {
        var res = new List<Preset>();
        foreach (var f in Directory.EnumerateFiles(Dir, "*.json"))
            res.Add(new Preset { Name = Path.GetFileNameWithoutExtension(f), Data = JsonUtil.Load<PresetFile>(f) });
        return res.OrderBy(p => p.Data.Index).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Preset? Get(string name)
    {
        var p = PathOf(name);
        return File.Exists(p) ? new Preset { Name = name, Data = JsonUtil.Load<PresetFile>(p) } : null;
    }

    private void Save(string name, PresetFile data) => JsonUtil.Save(PathOf(name), data);

    private Preset Require(string name) => Get(name) ?? throw new UserError($"找不到預設組合「{name}」");

    private static void CheckWritable(Preset p)
    {
        if (p.Data.IsReadOnly) throw new UserError($"「{p.Name}」是唯讀的，請先取消唯讀");
    }

    public static PresetEntry EntryFor(ModEntry m, Dictionary<string, string>? prefs = null) => new()
    {
        ModId = m.Config.EnsureId(),
        FullPath = m.FullPath,
        CustomName = m.Config.CustomName,
        SourceUrl = m.Config.ModUrl,
        Preferences = prefs is { Count: > 0 } ? prefs : null,
        AddedAt = DateTime.Now.ToString("o"),
    };

    public void Create(string name, bool empty, bool savePreferences)
    {
        name = Names.Safe(name);
        if (File.Exists(PathOf(name))) throw new UserError("已經有同名的預設組合");
        var data = new PresetFile { Index = List().Count };
        if (!empty)
        {
            foreach (var m in _lib.AllMods().Where(m => m.Enabled))
                data.Mods.Add(EntryFor(m, savePreferences ? UserIni.Read(_game, m) : null));
        }
        Save(name, data);
    }

    public void Rename(string name, string newName)
    {
        newName = Names.Safe(newName);
        if (newName == name) return;
        if (File.Exists(PathOf(newName))) throw new UserError("已經有同名的預設組合");
        File.Move(PathOf(name), PathOf(newName));
    }

    public void Duplicate(string name)
    {
        var p = Require(name);
        var n = 2;
        string nw;
        do nw = $"{name} ({n++})"; while (File.Exists(PathOf(nw)));
        p.Data.IsReadOnly = false;
        p.Data.Index = List().Count;
        p.Data.Created = DateTime.Now;
        Save(nw, p.Data);
    }

    public void Delete(string name)
    {
        var p = PathOf(name);
        if (File.Exists(p)) File.Delete(p);
    }

    public void SetReadOnly(string name, bool ro)
    {
        var p = Require(name);
        p.Data.IsReadOnly = ro;
        Save(name, p.Data);
    }

    public void Reorder(List<string> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            var p = Get(names[i]);
            if (p == null) continue;
            p.Data.Index = i;
            Save(names[i], p.Data);
        }
    }

    public ModEntry? Resolve(PresetEntry e) => _lib.FindMod(e.ModId) ?? _lib.FindModByPath(e.FullPath);

    public void AddMods(string name, IEnumerable<ModEntry> mods)
    {
        var p = Require(name);
        CheckWritable(p);
        foreach (var m in mods)
        {
            var id = m.Config.EnsureId();
            if (p.Data.Mods.Any(e => e.ModId == id)) continue;
            p.Data.Mods.Add(EntryFor(m));
        }
        Save(name, p.Data);
    }

    public void RemoveMod(string name, PresetEntry entry)
    {
        var p = Require(name);
        CheckWritable(p);
        p.Data.Mods.RemoveAll(e => e.ModId == entry.ModId && Names.SameText(e.FullPath, entry.FullPath));
        Save(name, p.Data);
    }

    public void ReplaceMissing(string name, PresetEntry entry, ModEntry replacement)
    {
        var p = Require(name);
        CheckWritable(p);
        var i = p.Data.Mods.FindIndex(e => e.ModId == entry.ModId && Names.SameText(e.FullPath, entry.FullPath));
        var ne = EntryFor(replacement, entry.Preferences);
        if (i >= 0) p.Data.Mods[i] = ne;
        else p.Data.Mods.Add(ne);
        Save(name, p.Data);
    }

    public int ReplaceInAll(Guid oldId, string oldPath, ModEntry newMod)
    {
        var n = 0;
        foreach (var p in List())
        {
            var changed = false;
            for (var i = 0; i < p.Data.Mods.Count; i++)
            {
                var e = p.Data.Mods[i];
                if ((oldId != Guid.Empty && e.ModId == oldId) || Names.SameText(Library.Plain(e.FullPath), Library.Plain(oldPath)))
                {
                    p.Data.Mods[i] = EntryFor(newMod, e.Preferences);
                    changed = true;
                }
            }
            if (changed)
            {
                Save(p.Name, p.Data);
                n++;
            }
        }
        return n;
    }

    public Dictionary<Guid, List<string>> MembershipMap()
    {
        var map = new Dictionary<Guid, List<string>>();
        foreach (var p in List())
            foreach (var e in p.Data.Mods)
            {
                if (!map.TryGetValue(e.ModId, out var l)) map[e.ModId] = l = new List<string>();
                l.Add(p.Name);
            }
        return map;
    }

    public sealed record ApplyResult(int Enabled, int Disabled, List<PresetEntry> Missing, int PrefsWritten);

    public ApplyResult Apply(string name, bool syncPreferences)
    {
        var p = Require(name);
        _lib.Scan();
        if (syncPreferences)
        {
            try { UserIni.SaveToMods(_game, _lib.AllMods()); }
            catch (Exception e) { Log.Warn("切換前保存狀態失敗：" + e.Message); }
        }

        var wanted = new HashSet<ModEntry>();
        var missing = new List<PresetEntry>();
        foreach (var e in p.Data.Mods)
        {
            var m = Resolve(e);
            if (m == null) { missing.Add(e); e.IsMissing = true; }
            else { wanted.Add(m); e.IsMissing = false; }
        }
        if (!p.Data.IsReadOnly) Save(name, p.Data);

        int on = 0, off = 0;
        foreach (var m in _lib.AllMods().ToList())
        {
            var want = wanted.Contains(m);
            if (m.Enabled == want) continue;
            try
            {
                _lib.SetEnabled(m, want);
                if (want) on++; else off++;
            }
            catch (Exception ex) { Log.Warn($"套用預設組合時切換 {m.FullPath} 失敗：{ex.Message}"); }
        }

        var prefs = 0;
        if (syncPreferences)
        {
            var items = new List<(ModEntry, Dictionary<string, string>)>();
            foreach (var e in p.Data.Mods)
            {
                var m = Resolve(e);
                if (m == null) continue;
                var pr = e.Preferences is { Count: > 0 } ? e.Preferences : m.Config.Preferences;
                if (pr.Count > 0) items.Add((m, new Dictionary<string, string>(pr, StringComparer.OrdinalIgnoreCase)));
            }
            try { prefs = UserIni.Apply(_game, items); }
            catch (Exception ex) { Log.Warn("寫回狀態失敗：" + ex.Message); }
        }
        return new ApplyResult(on, off, missing, prefs);
    }

    public int SavePreferencesToPreset(string name)
    {
        var p = Require(name);
        CheckWritable(p);
        var n = 0;
        foreach (var e in p.Data.Mods)
        {
            var m = Resolve(e);
            if (m == null) continue;
            var pr = UserIni.Read(_game, m);
            e.Preferences = pr.Count > 0 ? pr : null;
            if (pr.Count > 0) n++;
        }
        Save(name, p.Data);
        return n;
    }

    public string ImportFile(string file, bool overwrite)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var dest = PathOf(name);
        if (File.Exists(dest) && !overwrite)
        {
            var n = 2;
            string nw;
            do nw = $"{name} ({n++})"; while (File.Exists(PathOf(nw)));
            name = nw;
            dest = PathOf(name);
        }
        var data = JsonUtil.Load<PresetFile>(file);
        Save(name, data);
        return name;
    }

    public void SaveRaw(string name, PresetFile data) => Save(name, data);
}
