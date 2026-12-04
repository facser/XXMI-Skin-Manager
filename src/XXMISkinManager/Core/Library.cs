using System.Text.RegularExpressions;

namespace XXMISkinManager.Core;

public sealed class ModEntry
{
    public required CharacterEntry Owner { get; set; }
    public required string Folder { get; set; }
    public required ModConfig Config { get; set; }
    public string? Image { get; set; }
    public DateTime Added { get; set; }

    public string FullPath => Path.Combine(Owner.FullPath, Folder);
    public bool Enabled => !Library.IsDisabledName(Folder);
    public string PlainName => Library.Plain(Folder);
    public string DisplayName => Config.CustomName ?? PlainName;
    public string Skin => Config.CharacterSkinOverride ?? "";

    public string Key => Owner.Key + "/" + PlainName.ToLowerInvariant();

    public override string ToString() => DisplayName;
}

public sealed class CharacterEntry
{
    public required CategoryConfig Category { get; set; }
    public required string Folder { get; set; }
    public required string FullPath { get; set; }
    public CharacterMeta Meta { get; set; } = new();
    public string? Avatar { get; set; }
    public List<ModEntry> Mods { get; set; } = new();

    public bool IsLoose { get; set; }

    public string Key => Category.Id + "/" + Folder;
    public string DisplayName => IsLoose ? $"未分類（{Category.Name}）" : (Meta.DisplayName ?? Folder);
    public int EnabledCount => Mods.Count(m => m.Enabled);
    public DateTime NewestMod => Mods.Count == 0 ? DateTime.MinValue : Mods.Max(m => m.Added);

    public override string ToString() => DisplayName;
}

public sealed class Library
{
    public const string DIS = "DISABLED_";
    private static readonly Regex DisRx = new("^DISABLED_?", RegexOptions.IgnoreCase);

    public static bool IsDisabledName(string folder) => folder.StartsWith("DISABLED", StringComparison.OrdinalIgnoreCase);
    public static string Plain(string folder) => DisRx.Replace(folder, "");

    public static Library? Current { get; private set; }

    public GameConfig Game { get; }
    private readonly object _lock = new();
    private List<CharacterEntry> _chars = new();

    public Library(GameConfig game) => Game = game;

    public static Library Open(GameConfig game)
    {
        var lib = new Library(game);
        Current = lib;
        return lib;
    }

    public static void Close() => Current = null;

    public List<CharacterEntry> Characters
    {
        get { lock (_lock) return _chars.ToList(); }
    }

    public CharacterEntry? Find(string key)
    {
        lock (_lock) return _chars.FirstOrDefault(c => Names.SameText(c.Key, key));
    }

    public IEnumerable<ModEntry> AllMods() => Characters.SelectMany(c => c.Mods);

    public ModEntry? FindMod(Guid id) =>
        id == Guid.Empty ? null : AllMods().FirstOrDefault(m => m.Config.Id == id);

    public ModEntry? FindModByPath(string path)
    {
        try
        {
            var full = Path.GetFullPath(path.TrimEnd('\\', '/'));
            var parent = Path.GetDirectoryName(full) ?? "";
            var plain = Plain(Path.GetFileName(full));
            return AllMods().FirstOrDefault(m =>
                Names.SameText(Path.GetFullPath(m.Owner.FullPath), parent) && Names.SameText(m.PlainName, plain));
        }
        catch { return null; }
    }

    public string ModsRoot
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Game.ModsRoot)) throw new UserError("此遊戲尚未設定 Mods 資料夾");
            return Game.ModsRoot;
        }
    }

    public string CategoryDir(CategoryConfig c) =>
        string.IsNullOrEmpty(c.Folder) ? ModsRoot : Path.Combine(ModsRoot, c.Folder);

    public CategoryConfig DefaultCategory =>
        Game.Categories.FirstOrDefault() ?? throw new UserError("此遊戲沒有任何分類，請到設定新增");

    public static bool IsModDir(string d)
    {
        try
        {
            if (IsDisabledName(Path.GetFileName(d))) return true;
            if (File.Exists(Path.Combine(d, ModConfig.FileName))) return true;
            return Directory.EnumerateFiles(d, "*.ini").Any();
        }
        catch { return false; }
    }

    public void Scan()
    {
        var res = new List<CharacterEntry>();
        if (string.IsNullOrWhiteSpace(Game.ModsRoot) || !Directory.Exists(Game.ModsRoot))
        {
            lock (_lock) _chars = res;
            return;
        }

        var reserved = Game.Categories
            .Where(c => !string.IsNullOrEmpty(c.Folder))
            .Select(c => c.Folder.Split('\\', '/')[0])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var cat in Game.Categories)
        {
            var dir = CategoryDir(cat);
            if (!Directory.Exists(dir)) continue;
            var loose = new CharacterEntry { Category = cat, Folder = "", FullPath = dir, IsLoose = true };
            foreach (var sub in SafeDirs(dir))
            {
                var name = Path.GetFileName(sub);
                if (name.StartsWith('.')) continue;
                if (string.IsNullOrEmpty(cat.Folder) && reserved.Contains(name)) continue;
                if (IsModDir(sub))
                {
                    loose.Mods.Add(LoadMod(loose, name));
                    continue;
                }
                res.Add(LoadCharacter(cat, sub));
            }
            if (loose.Mods.Count > 0) res.Add(loose);
        }
        lock (_lock) _chars = res;
    }

    public CharacterEntry? Rescan(string key)
    {
        var old = Find(key);
        if (old == null) { Scan(); return Find(key); }
        CharacterEntry? fresh = null;
        if (old.IsLoose)
        {
            Scan();
            return Find(key);
        }
        if (Directory.Exists(old.FullPath)) fresh = LoadCharacter(old.Category, old.FullPath);
        lock (_lock)
        {
            var i = _chars.FindIndex(c => Names.SameText(c.Key, key));
            if (i >= 0)
            {
                if (fresh == null) _chars.RemoveAt(i);
                else _chars[i] = fresh;
            }
            else if (fresh != null) _chars.Add(fresh);
        }
        return fresh;
    }

    private static List<string> SafeDirs(string dir)
    {
        try
        {
            return Directory.EnumerateDirectories(dir).OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception e)
        {
            Log.Warn($"無法讀取資料夾 {dir}：{e.Message}");
            return new List<string>();
        }
    }

    private CharacterEntry LoadCharacter(CategoryConfig cat, string dir)
    {
        var ch = new CharacterEntry
        {
            Category = cat,
            Folder = Path.GetFileName(dir),
            FullPath = dir,
            Meta = CharacterMeta.Load(dir),
            Avatar = FindImage(dir, CharacterMeta.AvatarName),
        };
        foreach (var sub in SafeDirs(dir))
        {
            var n = Path.GetFileName(sub);
            if (n.StartsWith('.')) continue;
            ch.Mods.Add(LoadMod(ch, n));
        }
        return ch;
    }

    private static ModEntry LoadMod(CharacterEntry owner, string folder)
    {
        var full = Path.Combine(owner.FullPath, folder);
        var cfg = ModConfig.Load(full);
        return new ModEntry
        {
            Owner = owner,
            Folder = folder,
            Config = cfg,
            Image = cfg.ImageFullPath ?? FindCover(full),
            Added = cfg.DateAdded ?? ModConfig.SafeCreationTime(full),
        };
    }

    public static string? FindImage(string dir, string prefix)
    {
        foreach (var e in FileOps.ImageExt)
        {
            var p = Path.Combine(dir, prefix + e);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    public static string? FindCover(string modDir)
    {
        var p = FindImage(modDir, ModConfig.CoverName);
        if (p != null) return p;
        try
        {
            var imgs = Directory.EnumerateFiles(modDir).Where(FileOps.IsImage).ToList();
            return imgs.FirstOrDefault(f =>
                       Path.GetFileName(f).Contains("preview", StringComparison.OrdinalIgnoreCase) ||
                       Path.GetFileName(f).Contains("cover", StringComparison.OrdinalIgnoreCase))
                   ?? imgs.FirstOrDefault();
        }
        catch { return null; }
    }

    public static void ClearImage(string dir, string prefix)
    {
        foreach (var e in FileOps.ImageExt)
        {
            var p = Path.Combine(dir, prefix + e);
            if (File.Exists(p)) File.Delete(p);
        }
    }

    public static string SaveImage(string dir, string prefix, byte[] data, string ext)
    {
        ext = ext.ToLowerInvariant();
        if (!FileOps.ImageExt.Contains(ext)) ext = ".png";
        ClearImage(dir, prefix);
        var p = Path.Combine(dir, prefix + ext);
        File.WriteAllBytes(p, data);
        return p;
    }

    public void SetEnabled(ModEntry m, bool on)
    {
        if (m.Enabled == on) return;
        var nw = on ? Plain(m.Folder) : DIS + m.Folder;
        var dst = Path.Combine(m.Owner.FullPath, nw);
        if (Directory.Exists(dst)) throw new UserError($"已經有同名資料夾：{nw}\n請先處理重複的 mod。");
        FileOps.MoveDir(m.FullPath, dst);
        m.Folder = nw;
        m.Config.Relocate(dst);
    }

    public void Toggle(ModEntry m)
    {
        if (!m.Enabled && m.Owner.Meta.SingleSelect) EnableExclusive(m);
        else SetEnabled(m, !m.Enabled);
    }

    public void EnableExclusive(ModEntry m)
    {
        foreach (var o in m.Owner.Mods.ToList())
            if (o != m && o.Enabled && Names.SameText(o.Skin, m.Skin)) SetEnabled(o, false);
        SetEnabled(m, true);
    }

    public void DisableAll(CharacterEntry ch)
    {
        foreach (var m in ch.Mods.ToList()) SetEnabled(m, false);
    }

    public void DisableAllMods()
    {
        foreach (var m in AllMods().ToList())
        {
            try { SetEnabled(m, false); }
            catch (Exception e) { Log.Warn($"停用 {m.FullPath} 失敗：{e.Message}"); }
        }
    }

    public void Move(ModEntry m, CharacterEntry target, string? skin = null)
    {
        if (target.Key != m.Owner.Key)
        {
            Directory.CreateDirectory(target.FullPath);
            var dst = Path.Combine(target.FullPath, m.Folder);
            if (Directory.Exists(dst) || Directory.Exists(Path.Combine(target.FullPath, m.Enabled ? DIS + m.Folder : Plain(m.Folder))))
                throw new UserError($"「{target.DisplayName}」裡已經有同名的 mod：{m.PlainName}");
            FileOps.MoveDir(m.FullPath, dst);
            m.Config.Relocate(dst);
        }
        if (skin != null)
        {
            m.Config.CharacterSkinOverride = skin;
            m.Config.Save();
        }
    }

    public void Delete(ModEntry m)
    {
        var dest = AppPaths.Trash(Game.Id);
        var ch = m.Owner.IsLoose ? "_" : Names.Safe(m.Owner.Folder);
        FileOps.MoveDir(m.FullPath, Path.Combine(dest, $"{DateTime.Now:yyyyMMdd-HHmmss}_{ch}_{m.Folder}"));
    }

    public void RenameFolder(ModEntry m, string newPlain)
    {
        newPlain = Names.Safe(newPlain);
        if (newPlain == m.PlainName) return;
        var nw = m.Enabled ? newPlain : DIS + newPlain;
        var dst = Path.Combine(m.Owner.FullPath, nw);
        if (Directory.Exists(dst) || Directory.Exists(Path.Combine(m.Owner.FullPath, m.Enabled ? DIS + newPlain : newPlain)))
            throw new UserError("已經有同名的資料夾");
        FileOps.MoveDir(m.FullPath, dst);
        m.Folder = nw;
        m.Config.Relocate(dst);
    }

    public CharacterEntry CreateCharacter(CategoryConfig cat, string folder, CharacterMeta meta)
    {
        folder = Names.Safe(folder);
        var dir = Path.Combine(CategoryDir(cat), folder);
        if (Directory.Exists(dir)) throw new UserError("這個分類裡已經有同名的角色資料夾");
        Directory.CreateDirectory(dir);
        meta.Save(dir);
        Scan();
        return Find(cat.Id + "/" + folder)!;
    }

    public CharacterEntry GetOrCreateCharacter(CategoryConfig cat, string folder)
    {
        var existing = Find(cat.Id + "/" + folder);
        if (existing != null) return existing;
        var dir = Path.Combine(CategoryDir(cat), Names.Safe(folder));
        Directory.CreateDirectory(dir);
        Scan();
        return Find(cat.Id + "/" + Path.GetFileName(dir))!;
    }

    public CharacterEntry Others()
    {
        var cat = DefaultCategory;
        return GetOrCreateCharacter(cat, string.IsNullOrWhiteSpace(Game.OthersFolder) ? "Others" : Game.OthersFolder);
    }

    public void RenameCharacter(CharacterEntry ch, string newFolder, CategoryConfig? newCat = null)
    {
        if (ch.IsLoose) throw new UserError("未分類不是真正的角色資料夾");
        newFolder = Names.Safe(newFolder);
        var cat = newCat ?? ch.Category;
        var dst = Path.Combine(CategoryDir(cat), newFolder);
        var sameIgnoreCase = Names.SameText(Path.GetFullPath(dst), Path.GetFullPath(ch.FullPath));
        if (string.Equals(Path.GetFullPath(dst), Path.GetFullPath(ch.FullPath), StringComparison.Ordinal)) return;
        if (Directory.Exists(dst) && !sameIgnoreCase) throw new UserError("目標位置已經有同名的資料夾");
        var oldKey = ch.Key;
        if (sameIgnoreCase)
        {
            var tmp = ch.FullPath + "_tmp_" + Guid.NewGuid().ToString("N")[..6];
            Directory.Move(ch.FullPath, tmp);
            Directory.Move(tmp, dst);
        }
        else FileOps.MoveDir(ch.FullPath, dst);
        var newKey = cat.Id + "/" + newFolder;
        var i = Game.Pinned.FindIndex(p => Names.SameText(p, oldKey));
        if (i >= 0) { Game.Pinned[i] = newKey; Settings.Save(); }
        Scan();
    }

    public void DeleteCharacter(CharacterEntry ch)
    {
        if (ch.IsLoose) throw new UserError("未分類不是真正的角色資料夾");
        FileOps.MoveDir(ch.FullPath, Path.Combine(AppPaths.Trash(Game.Id), $"{DateTime.Now:yyyyMMdd-HHmmss}_角色_{ch.Folder}"));
        Game.Pinned.RemoveAll(p => Names.SameText(p, ch.Key));
        Settings.Save();
        Scan();
    }

    public void SaveMeta(CharacterEntry ch)
    {
        if (ch.IsLoose) return;
        ch.Meta.Save(ch.FullPath);
    }

    private List<(string Term, CharacterEntry Ch)> BuildIndex()
    {
        var res = new List<(string, CharacterEntry)>();
        var othersName = Game.OthersFolder;
        foreach (var c in Characters)
        {
            if (c.IsLoose || Names.SameText(c.Folder, othersName) || c.Meta.IsDisabled) continue;
            var terms = new List<string> { c.Folder };
            if (c.Meta.DisplayName != null) terms.Add(c.Meta.DisplayName);
            terms.AddRange(c.Meta.Keys);
            terms.AddRange(c.Meta.Skins);
            foreach (var t in terms.Select(t => t.Trim().ToLowerInvariant()).Where(t => t.Length >= 2).Distinct())
                res.Add((t, c));
        }
        return res;
    }

    public CharacterEntry? Guess(params string?[] texts)
    {
        var hay = string.Join(" ", texts.Where(t => !string.IsNullOrWhiteSpace(t))).ToLowerInvariant();
        if (hay.Length == 0) return null;
        CharacterEntry? best = null;
        var blen = 0;
        foreach (var (term, ch) in BuildIndex())
        {
            if (term.Length > blen && hay.Contains(term))
            {
                best = ch;
                blen = term.Length;
            }
        }
        return best;
    }

    private static string?[] GuessTexts(ModEntry m)
    {
        return [m.Config.CustomName, m.PlainName];
    }

    public (int Moved, int Left) AutoSort(bool moveUnknownToOthers = true)
    {
        Scan();
        int moved = 0, left = 0;
        var othersName = Game.OthersFolder;
        var targets = Characters.Where(c => c.IsLoose || Names.SameText(c.Folder, othersName)).ToList();
        foreach (var src in targets)
        {
            foreach (var m in src.Mods.ToList())
            {
                var ch = Guess(GuessTexts(m));
                try
                {
                    if (ch != null)
                    {
                        Move(m, ch);
                        moved++;
                    }
                    else if (src.IsLoose && moveUnknownToOthers)
                    {
                        Move(m, Others());
                        left++;
                    }
                    else left++;
                }
                catch (Exception e)
                {
                    Log.Warn($"自動分類 {m.FullPath} 失敗：{e.Message}");
                    left++;
                }
            }
        }
        Scan();
        return (moved, left);
    }

    public int Randomize(ICollection<string> categoryIds, bool allowNone)
    {
        var rnd = new Random();
        var changed = 0;
        foreach (var ch in Characters.Where(c => !c.IsLoose && categoryIds.Contains(c.Category.Id) && c.Mods.Count > 0))
        {
            foreach (var group in ch.Mods.GroupBy(m => m.Skin.ToLowerInvariant()).ToList())
            {
                var list = group.ToList();
                var n = rnd.Next(list.Count + (allowNone ? 1 : 0));
                var pick = n < list.Count ? list[n] : null;
                foreach (var m in list)
                {
                    try
                    {
                        var want = m == pick;
                        if (m.Enabled != want)
                        {
                            SetEnabled(m, want);
                            changed++;
                        }
                    }
                    catch (Exception e) { Log.Warn(e.Message); }
                }
            }
        }
        return changed;
    }

    public List<string> FindEmptyFolders()
    {
        var res = new List<string>();
        var keep = Game.Categories.Select(c => Path.GetFullPath(CategoryDir(c))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        keep.Add(Path.GetFullPath(ModsRoot));
        void Walk(string d)
        {
            foreach (var sub in SafeDirs(d)) Walk(sub);
            try
            {
                if (!keep.Contains(Path.GetFullPath(d)) && !Directory.EnumerateFileSystemEntries(d).Any(e => !res.Contains(e)))
                    res.Add(d);
            }
            catch { }
        }
        if (Directory.Exists(ModsRoot)) Walk(ModsRoot);
        return res;
    }

    public int DeleteFolders(IEnumerable<string> dirs)
    {
        var n = 0;
        foreach (var d in dirs.OrderByDescending(d => d.Length))
        {
            try
            {
                if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any())
                {
                    Directory.Delete(d);
                    n++;
                }
            }
            catch (Exception e) { Log.Warn(e.Message); }
        }
        return n;
    }

    public enum ExportStatus { Keep, EnableAll, DisableAll }

    public static bool IsManagerFile(string name) =>
        name.StartsWith(".JASM_", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(".xsm_", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".xsm_bak", StringComparison.OrdinalIgnoreCase);

    public (int Count, string Dest) Export(string dest, bool keepStructure, bool removeConfig, ExportStatus status, bool onlyEnabled)
    {
        dest = dest.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(dest)) throw new UserError("請選擇完整的資料夾路徑，例如 D:\\ModBackup");
        if (FileOps.IsInside(dest, ModsRoot) || FileOps.IsInside(ModsRoot, dest))
            throw new UserError("匯出資料夾不能和 Mods 資料夾重疊");
        var n = 0;
        foreach (var m in AllMods().ToList())
        {
            if (onlyEnabled && !m.Enabled) continue;
            var name = status switch
            {
                ExportStatus.EnableAll => m.PlainName,
                ExportStatus.DisableAll => DIS + m.PlainName,
                _ => m.Folder,
            };
            var parent = keepStructure
                ? (m.Owner.IsLoose ? CategoryRel(m.Owner.Category) : Path.Combine(CategoryRel(m.Owner.Category), m.Owner.Folder))
                : "";
            var target = Path.Combine(dest, parent, name);
            if (!keepStructure && Directory.Exists(target)) target = FileOps.UniqueDir(Path.Combine(dest, parent), name);
            FileOps.CopyDir(m.FullPath, target, removeConfig ? n2 => !IsManagerFile(n2) : null);
            n++;
        }
        return (n, dest);
    }

    private static string CategoryRel(CategoryConfig c) => c.Folder ?? "";
}
