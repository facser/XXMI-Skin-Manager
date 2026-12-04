using System.Text.Json.Nodes;

namespace XXMISkinManager.Core;

public sealed class MigrationReport
{
    public List<string> Lines { get; } = new();
    public int Warnings { get; private set; }
    public void Add(string s) { Lines.Add(s); Log.Info("[匯入] " + s); }
    public void Warn(string s) { Lines.Add("⚠ " + s); Warnings++; Log.Warn("[匯入] " + s); }
    public override string ToString() => string.Join("\n", Lines);
}

public sealed class JasmGameData
{
    public string GameKey { get; init; } = "";
    public string DataFolder { get; init; } = "";
    public string? ModsFolder { get; init; }
    public string? MigotoFolder { get; init; }
    public int PresetCount { get; init; }

    public string DisplayName => JasmImport.GameName(GameKey);
    public override string ToString() => $"{DisplayName}（{ModsFolder ?? "沒有設定 Mods 資料夾"}）";
}

public static class JasmImport
{
    public static string JasmAppData =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JASM");

    public static string GameName(string key) => key.ToLowerInvariant() switch
    {
        "genshin" or "" => "原神",
        "honkai" => "崩壞：星穹鐵道",
        "wuwa" => "鳴潮",
        "zzz" => "絕區零",
        _ => key,
    };

    public static string? Importer(string key) => key.ToLowerInvariant() switch
    {
        "genshin" or "" => "GIMI",
        "honkai" => "SRMI",
        "wuwa" => "WWMI",
        "zzz" => "ZZMI",
        _ => null,
    };

    private static JsonNode? GetCI(JsonNode? o, string key) =>
        (o as JsonObject)?.FirstOrDefault(kv => Names.SameText(kv.Key, key)).Value;

    public static List<JasmGameData> Discover(string? appDataRoot = null)
    {
        var root = appDataRoot ?? JasmAppData;
        var res = new List<JasmGameData>();
        if (!Directory.Exists(root)) return res;
        foreach (var d in Directory.EnumerateDirectories(root, "ApplicationData*"))
        {
            var name = Path.GetFileName(d);
            if (name.EndsWith("_Debug", StringComparison.OrdinalIgnoreCase)) continue;
            var key = name.Contains('_') ? name[(name.IndexOf('_') + 1)..] : "";
            var ls = JsonUtil.ReadObject(Path.Combine(d, "LocalSettings.json"));
            var opt = GetCI(ls, "ModManagerOptions");
            if (opt is JsonValue v && v.TryGetValue<string>(out var inner)) opt = JsonUtil.ParseOrNull(inner);
            var presets = Path.Combine(d, "Presets");
            res.Add(new JasmGameData
            {
                GameKey = key,
                DataFolder = d,
                ModsFolder = GetCI(opt, "ModsFolderPath")?.ToString(),
                MigotoFolder = GetCI(opt, "GimiRootFolderPath")?.ToString(),
                PresetCount = Directory.Exists(presets) ? Directory.EnumerateFiles(presets, "*.json").Count() : 0,
            });
        }
        return res;
    }

    public static string? AssetsDir(string? installDir, string gameKey)
    {
        if (string.IsNullOrWhiteSpace(installDir)) return null;
        var key = gameKey.Length == 0 ? "Genshin" : gameKey;
        foreach (var c in new[]
                 {
                     Path.Combine(installDir, "Assets", "Games", key),
                     Path.Combine(installDir, "JASM", "Assets", "Games", key),
                 })
            if (Directory.Exists(c)) return c;
        return null;
    }

    public sealed class Options
    {
        public bool ImportPresets { get; set; } = true;
        public bool OverwritePresets { get; set; }
        public bool ImportCharacterData { get; set; } = true;
        public bool OverwriteCharacterData { get; set; }

        public string Language { get; set; } = "en";

        public bool CreateEmptyCharacterFolders { get; set; } = true;

        public bool DownloadFromGitHub { get; set; } = true;
    }

    public static GameConfig Import(JasmGameData src, string? installDir, Options opt, MigrationReport rep)
    {
        if (string.IsNullOrWhiteSpace(src.ModsFolder) || !Directory.Exists(src.ModsFolder))
            throw new UserError("找不到 JASM 的 Mods 資料夾：" + (src.ModsFolder ?? "（未設定）"));

        var s = Settings.Current;
        var existing = s.Games.FirstOrDefault(g => Names.SameText(Path.GetFullPath(g.ModsRoot), Path.GetFullPath(src.ModsFolder)));
        var game = existing ?? new GameConfig { Id = Settings.NewGameId(src.DisplayName), Name = src.DisplayName };
        game.ModsRoot = src.ModsFolder;
        game.ImporterRoot = src.MigotoFolder ?? Path.GetDirectoryName(src.ModsFolder) ?? "";
        game.XxmiImporter = Importer(src.GameKey) ?? game.XxmiImporter;
        if (string.IsNullOrWhiteSpace(game.XxmiExe)) game.XxmiExe = Xxmi.FindLauncher() ?? "";
        game.LaunchMode = "xxmi";
        game.OthersFolder = "Others";

        var cats = new List<CategoryConfig>();
        foreach (var d in Directory.EnumerateDirectories(src.ModsFolder))
        {
            var n = Path.GetFileName(d);
            if (n.StartsWith('.') || Library.IsModDir(d)) continue;
            cats.Add(new CategoryConfig { Id = n, Name = Settings.JasmCategoryName(n), Folder = n });
        }
        cats = cats.OrderBy(c => Names.SameText(c.Folder, "Character") ? 0 : 1).ThenBy(c => c.Folder).ToList();
        game.Categories = cats.Count > 0 ? cats : Settings.JasmLayout();
        if (existing == null) s.Games.Add(game);
        s.CurrentGameId = game.Id;
        Settings.Save();
        rep.Add($"遊戲「{game.Name}」：Mods = {game.ModsRoot}");
        rep.Add($"分類：{string.Join("、", game.Categories.Select(c => c.Name))}");

        var lib = Library.Open(game);
        lib.Scan();

        if (opt.ImportCharacterData)
        {
            var assets = AssetsDir(installDir, src.GameKey);
            if (assets == null && !string.IsNullOrWhiteSpace(installDir))
                rep.Warn("在 JASM 程式資料夾裡找不到 Assets\\Games\\" + KeyOf(src.GameKey) + (opt.DownloadFromGitHub ? "，改從 GitHub 下載" : "，略過角色資料"));
            if (assets == null && opt.DownloadFromGitHub)
            {
                try { assets = DownloadAssets(src.GameKey, null).GetAwaiter().GetResult(); }
                catch (Exception e) { rep.Warn("從 GitHub 下載 JASM 角色資料失敗：" + e.Message); }
            }
            if (assets != null) ImportCharacterData(lib, assets, opt, rep);
            ImportOverrides(lib, src, opt, rep);
            lib.Scan();
        }

        if (opt.ImportPresets)
        {
            var dir = Path.Combine(src.DataFolder, "Presets");
            if (Directory.Exists(dir))
            {
                var ps = new PresetService(game, lib);
                var n = 0;
                foreach (var f in Directory.EnumerateFiles(dir, "*.json"))
                {
                    try
                    {
                        ps.ImportFile(f, opt.OverwritePresets);
                        n++;
                    }
                    catch (Exception e) { rep.Warn($"預設組合 {Path.GetFileName(f)} 匯入失敗：{e.Message}"); }
                }
                rep.Add($"匯入預設組合：{n} 個");
            }
        }

        var mods = lib.AllMods().ToList();
        rep.Add($"共有 {lib.Characters.Count(c => !c.IsLoose)} 個角色資料夾、{mods.Count} 個 mod（其中 {mods.Count(m => m.Config.Exists)} 個有 JASM 設定）");
        return game;
    }

    public static readonly string[] GameKeys = ["Genshin", "Honkai", "WuWa", "ZZZ"];

    public static string KeyOf(string gameKey) => gameKey.Length == 0 ? "Genshin" : gameKey;

    public static string? KeyForImporter(string? importer) => importer?.ToUpperInvariant() switch
    {
        "GIMI" => "Genshin",
        "SRMI" => "Honkai",
        "WWMI" => "WuWa",
        "ZZMI" => "ZZZ",
        _ => null,
    };

    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
        return c;
    }

    private const string RawBase = "https://raw.githubusercontent.com/Jorixon/JASM/main/src/GIMI-ModManager.WinUI/Assets/Games/";

    public static async Task<string> DownloadAssets(string gameKey, IProgress<string>? progress, CancellationToken ct = default)
    {
        var key = KeyOf(gameKey);
        var dir = Path.Combine(AppPaths.Cache, "JASM", key);
        Directory.CreateDirectory(dir);
        var lists = new (string File, string ImageFolder)[]
        {
            ("characters.json", "Characters"), ("npcs.json", "Npcs"), ("objects.json", "Objects"),
            ("weapons.json", "Weapons"), ("elements.json", "Elements"),
        };

        async Task<bool> Fetch(string rel, bool overwrite)
        {
            var dest = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!overwrite && File.Exists(dest) && new FileInfo(dest).Length > 0) return true;
            var url = RawBase + Uri.EscapeDataString(key) + "/" + string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));
            using var resp = await Http.GetAsync(url, ct);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return false;
            resp.EnsureSuccessStatusCode();
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            await File.WriteAllBytesAsync(dest, await resp.Content.ReadAsByteArrayAsync(ct), ct);
            return true;
        }

        progress?.Report("下載角色清單…");
        foreach (var (file, _) in lists)
        {
            await Fetch(file, true);
            await Fetch("Languages/zh-cn/" + file, true);
        }
        if (!File.Exists(Path.Combine(dir, "characters.json")))
            throw new UserError($"GitHub 上找不到 JASM 的 {key} 角色資料");

        var images = new List<string>();
        foreach (var (file, folder) in lists)
            foreach (var item in ReadList(Path.Combine(dir, file)))
                if (item.Str("Image") is { Length: > 0 } img) images.Add(folder + "/" + img);
        images = images.Distinct().ToList();

        var done = 0;
        var failed = 0;
        using var gate = new SemaphoreSlim(6);
        var tasks = images.Select(async rel =>
        {
            await gate.WaitAsync(ct);
            try
            {
                if (!await Fetch("Images/" + rel, false)) Interlocked.Increment(ref failed);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Interlocked.Increment(ref failed);
                Log.Warn($"下載 JASM 圖片 {rel} 失敗：{e.Message}");
            }
            finally
            {
                gate.Release();
                var n = Interlocked.Increment(ref done);
                if (n % 10 == 0 || n == images.Count) progress?.Report($"下載頭像與圖示… {n} / {images.Count}");
            }
        });
        await Task.WhenAll(tasks);
        if (failed > 0) Log.Warn($"JASM {key}：{failed} 張圖片下載失敗");
        return dir;
    }

    public static void ImportCharacterData(Library lib, string assets, Options opt, MigrationReport rep)
    {
        ImportAssets(lib, assets, opt, rep);
        try
        {
            var n = ElementService.ImportFromJasm(lib.Game, assets, opt.Language, opt.OverwriteCharacterData);
            rep.Add($"匯入屬性與圖示：{n} 個");
        }
        catch (Exception e) { rep.Warn("匯入屬性圖示失敗：" + e.Message); }
        lib.Scan();
    }

    private static List<JsonObject> ReadList(string path)
    {
        if (!File.Exists(path)) return new List<JsonObject>();
        return (JsonUtil.ParseOrNull(File.ReadAllText(path)) as JsonArray)?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();
    }

    private static void ImportAssets(Library lib, string assets, Options opt, MigrationReport rep)
    {
        var files = new (string File, string Category)[]
        {
            ("characters.json", "Character"), ("npcs.json", "NPC"), ("objects.json", "Object"), ("weapons.json", "Weapon"),
        };
        var lang = opt.Language == "zh-cn" ? Path.Combine(assets, "Languages", "zh-cn") : null;
        var elementNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (lang != null)
            foreach (var e in ReadList(Path.Combine(lang, "elements.json")))
                if (e.Str("InternalName") is { } k && e.Str("DisplayName") is { } v) elementNames[k] = v;

        var images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var imgRoot = Path.Combine(assets, "Images");
        if (Directory.Exists(imgRoot))
            foreach (var f in Directory.EnumerateFiles(imgRoot, "*", SearchOption.AllDirectories))
                images.TryAdd(Path.GetFileName(f), f);

        int updated = 0, created = 0;
        foreach (var (file, catId) in files)
        {
            var cat = lib.Game.Categories.FirstOrDefault(c => Names.SameText(c.Id, catId) || Names.SameText(c.Folder, catId));
            if (cat == null) continue;
            var localized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (lang != null)
                foreach (var e in ReadList(Path.Combine(lang, file)))
                    if (e.Str("InternalName") is { } k && e.Str("DisplayName") is { } v) localized[k] = v;

            foreach (var item in ReadList(Path.Combine(assets, file)))
            {
                var internalName = item.Str("InternalName");
                if (string.IsNullOrWhiteSpace(internalName)) continue;
                var dir = Path.Combine(lib.CategoryDir(cat), internalName.ToLowerInvariant());
                var existingDir = Directory.Exists(lib.CategoryDir(cat))
                    ? Directory.EnumerateDirectories(lib.CategoryDir(cat)).FirstOrDefault(d => Names.SameText(Path.GetFileName(d), internalName))
                    : null;
                if (existingDir == null)
                {
                    if (!opt.CreateEmptyCharacterFolders || catId == "Weapon") continue;
                    Directory.CreateDirectory(dir);
                    existingDir = dir;
                    created++;
                }

                var metaPath = Path.Combine(existingDir, CharacterMeta.FileName);
                if (File.Exists(metaPath) && !opt.OverwriteCharacterData) continue;
                var meta = CharacterMeta.Load(existingDir);
                meta.DisplayName = localized.GetValueOrDefault(internalName) ?? item.Str("DisplayName") ?? internalName;
                var keys = item.StrList("Keys");
                keys.Add(internalName);
                if (item.Str("DisplayName") is { } en) keys.Add(en);
                meta.Keys = meta.Keys.Concat(keys).Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(k => !Names.SameText(k, meta.DisplayName)).ToList();
                var el = item.Str("Element");
                if (!string.IsNullOrWhiteSpace(el) && !Names.SameText(el, "None")) meta.Element = elementNames.GetValueOrDefault(el) ?? el;
                meta.Rarity = item.Int("Rarity") ?? meta.Rarity;
                meta.ReleaseDate = item.Str("ReleaseDate") ?? meta.ReleaseDate;
                meta.IsMultiMod = item.Bool("IsMultiMod") ?? meta.IsMultiMod;
                if (item["InGameSkins"] is JsonArray skins)
                    meta.Skins = skins.OfType<JsonObject>().Select(x => x.Str("InternalName")).Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x!).ToList();
                meta.Save(existingDir);

                var img = item.Str("Image");
                if (img != null && images.TryGetValue(img, out var imgPath) &&
                    (opt.OverwriteCharacterData || Library.FindImage(existingDir, CharacterMeta.AvatarName) == null))
                {
                    try { Library.SaveImage(existingDir, CharacterMeta.AvatarName, File.ReadAllBytes(imgPath), Path.GetExtension(imgPath)); }
                    catch (Exception e) { rep.Warn($"複製頭像 {img} 失敗：{e.Message}"); }
                }
                updated++;
            }
        }
        rep.Add($"從 JASM 安裝資料夾匯入角色資料：{updated} 個" + (created > 0 ? $"（新建 {created} 個空資料夾）" : ""));
    }

    private static void ImportOverrides(Library lib, JasmGameData src, Options opt, MigrationReport rep)
    {
        var gs = JsonUtil.ReadObject(Path.Combine(src.DataFolder, "GameService.json"));
        var n = 0;
        foreach (var section in new[] { "CharacterOverrides", "CustomCharacters" })
        {
            if (GetCI(gs, section) is not JsonObject dict) continue;
            foreach (var (name, node) in dict)
            {
                if (node is not JsonObject o) continue;
                var ch = lib.Characters.FirstOrDefault(c => !c.IsLoose && Names.SameText(c.Folder, name));
                if (ch == null)
                {
                    if (section != "CustomCharacters") continue;
                    var cat = lib.Game.Categories.FirstOrDefault(c => Names.SameText(c.Id, "Character")) ?? lib.DefaultCategory;
                    var dir = Path.Combine(lib.CategoryDir(cat), name.ToLowerInvariant());
                    Directory.CreateDirectory(dir);
                    lib.Scan();
                    ch = lib.Find(cat.Id + "/" + Path.GetFileName(dir));
                    if (ch == null) continue;
                }
                var meta = ch.Meta;
                if (o.Str("DisplayName") is { Length: > 0 } dn) meta.DisplayName = dn;
                var keys = o.StrList("Keys");
                if (keys.Count > 0) meta.Keys = meta.Keys.Concat(keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (o.Bool("IsDisabled") is { } dis) meta.IsDisabled = dis;
                if (o.Bool("IsMultiMod") is { } mm) meta.IsMultiMod = mm;
                if (o.Str("Element") is { Length: > 0 } el) meta.Element = el;
                if (o.Int("Rarity") is { } r) meta.Rarity = r;
                if (o.Str("ReleaseDate") is { Length: > 0 } rd) meta.ReleaseDate = rd;
                meta.Save(ch.FullPath);
                var img = o.Str("Image");
                if (!string.IsNullOrWhiteSpace(img))
                {
                    var p = Path.IsPathRooted(img) ? img : Path.Combine(src.DataFolder, "CustomImages", img);
                    if (Uri.TryCreate(img, UriKind.Absolute, out var u) && u.IsFile) p = u.LocalPath;
                    if (File.Exists(p))
                    {
                        try { Library.SaveImage(ch.FullPath, CharacterMeta.AvatarName, File.ReadAllBytes(p), Path.GetExtension(p)); }
                        catch (Exception e) { rep.Warn("複製自訂頭像失敗：" + e.Message); }
                    }
                }
                n++;
            }
        }
        if (n > 0) rep.Add($"匯入 JASM 中修改過 / 自訂的角色：{n} 個");
    }
}
