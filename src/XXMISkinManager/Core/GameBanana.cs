using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XXMISkinManager.Core;

public sealed record GbFile(int FileId, string Name, long Size, string Description, DateTime Added, int Downloads, string DownloadUrl, string Md5);

public sealed record GbProfile(string ModId, string Url, string? Name, string? Author, string? Version, string? Category, string? SuperCategory, List<string> Images);

public static class GameBanana
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
        return c;
    }

    private static readonly Regex ModIdRx = new(@"gamebanana\.com/mods/(\d+)", RegexOptions.IgnoreCase);

    public static string? ParseModId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var m = ModIdRx.Match(url);
        return m.Success ? m.Groups[1].Value : null;
    }

    public static bool IsGbUrl(string? url) => ParseModId(url) != null;

    public static string ModUrl(string id) => $"https://gamebanana.com/mods/{id}";

    private static async Task<JsonObject> GetJson(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var text = await Http.GetStringAsync(url, ct);
                return JsonUtil.ParseOrNull(text) as JsonObject ?? throw new UserError("GameBanana 回傳的資料無法解析");
            }
            catch (HttpRequestException e) when (attempt < 2 && (int?)e.StatusCode is null or >= 500 or 429)
            {
                await Task.Delay(1500 * (attempt + 1), ct);
            }
            catch (HttpRequestException e)
            {
                throw new UserError(e.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? "GameBanana 上找不到這個 mod（可能已被刪除或隱藏）"
                    : "無法連線到 GameBanana：" + e.Message);
            }
        }
    }

    public static async Task<GbProfile> GetProfile(string modId, CancellationToken ct = default)
    {
        var d = await GetJson($"https://gamebanana.com/apiv11/Mod/{modId}/ProfilePage", ct);
        var imgs = new List<string>();
        if ((d["_aPreviewMedia"] as JsonObject)?["_aImages"] is JsonArray arr)
            foreach (var i in arr.OfType<JsonObject>())
            {
                var b = i.Str("_sBaseUrl");
                var f = i.Str("_sFile");
                if (b != null && f != null) imgs.Add(b + "/" + f);
            }
        return new GbProfile(modId, ModUrl(modId), d.Str("_sName"), d["_aSubmitter"].Str("_sName"), d.Str("_sVersion"),
            d["_aCategory"].Str("_sName"), d["_aSuperCategory"].Str("_sName"), imgs);
    }

    public static async Task<List<GbFile>> GetFiles(string modId, CancellationToken ct = default)
    {
        var d = await GetJson($"https://gamebanana.com/apiv11/Mod/{modId}/DownloadPage", ct);
        var res = new List<GbFile>();
        if (d["_aFiles"] is JsonArray arr)
            foreach (var f in arr.OfType<JsonObject>())
            {
                var id = f.Int("_idRow") ?? -1;
                if (id < 0) continue;
                res.Add(new GbFile(id, f.Str("_sFile") ?? $"{id}.zip", f.Int("_nFilesize") ?? 0, f.Str("_sDescription") ?? "",
                    DateTimeOffset.FromUnixTimeSeconds(f.Int("_tsDateAdded") ?? 0).LocalDateTime,
                    f.Int("_nDownloadCount") ?? 0, f.Str("_sDownloadUrl") ?? $"https://gamebanana.com/dl/{id}",
                    f.Str("_sMd5Checksum") ?? ""));
            }
        return res.OrderByDescending(f => f.Added).ToList();
    }

    public static async Task<byte[]?> DownloadImage(string url, CancellationToken ct = default)
    {
        try { return await Http.GetByteArrayAsync(url, ct); }
        catch { return null; }
    }

    public static async Task<string> Download(string modId, GbFile file, IProgress<double>? progress, CancellationToken ct)
    {
        var dir = Path.Combine(AppPaths.DownloadCache, modId);
        Directory.CreateDirectory(dir);
        var safeName = string.Concat(file.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var path = Path.Combine(dir, $"{file.FileId}_{safeName}");
        if (File.Exists(path) && (file.Md5.Length == 0 || Md5Of(path) == file.Md5.ToLowerInvariant()))
        {
            File.SetLastAccessTime(path, DateTime.Now);
            return path;
        }
        var tmp = path + ".part";
        using (var resp = await Http.GetAsync($"https://gamebanana.com/dl/{file.FileId}", HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? file.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(tmp);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        if (file.Md5.Length > 0 && Md5Of(tmp) != file.Md5.ToLowerInvariant())
        {
            File.Delete(tmp);
            throw new UserError("下載的檔案檢查碼不符，請再試一次");
        }
        File.Move(tmp, path, true);
        return path;
    }

    private static string Md5Of(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(MD5.HashData(s)).ToLowerInvariant();
    }

    public static long CacheSize() => Directory.Exists(AppPaths.DownloadCache) ? FileOps.DirSize(AppPaths.DownloadCache) : 0;

    public static void TrimCache(double limitGb)
    {
        try
        {
            if (!Directory.Exists(AppPaths.DownloadCache)) return;
            var limit = (long)(limitGb * 1024 * 1024 * 1024);
            var files = new DirectoryInfo(AppPaths.DownloadCache).EnumerateFiles("*", SearchOption.AllDirectories)
                .OrderBy(f => f.LastAccessTime).ToList();
            var total = files.Sum(f => f.Length);
            foreach (var f in files)
            {
                if (total <= limit) break;
                total -= f.Length;
                f.Delete();
            }
        }
        catch (Exception e) { Log.Warn("清理下載快取失敗：" + e.Message); }
    }

    public static async Task FillModInfo(ModEntry m, string url, bool overwriteName, CancellationToken ct = default)
    {
        var id = ParseModId(url) ?? throw new UserError("請貼 GameBanana mod 網址（…/mods/12345）");
        var p = await GetProfile(id, ct);
        var cfg = m.Config;
        cfg.ModUrl = ModUrl(id);
        if (overwriteName || cfg.CustomName == null) cfg.CustomName = p.Name;
        cfg.Author = p.Author ?? cfg.Author;
        cfg.Version = p.Version ?? cfg.Version;
        if (cfg.ImageFullPath == null && p.Images.Count > 0)
        {
            var data = await DownloadImage(p.Images[0], ct);
            if (data != null)
            {
                var path = Library.SaveImage(m.FullPath, ModConfig.CoverName, data, Path.GetExtension(p.Images[0]));
                cfg.SetImageRelative(path);
            }
        }
        cfg.LastChecked = DateTime.Now;
        cfg.Save();
    }
}

public class ModUpdateNotice
{
    public Guid ModId { get; set; }
    public string ModPath { get; set; } = "";
    public string ModName { get; set; } = "";
    public string CharacterKey { get; set; } = "";
    public string GbModId { get; set; } = "";
    public DateTime Found { get; set; } = DateTime.Now;
    public List<string> NewFiles { get; set; } = new();
}

public class ModUpdateStore
{
    public List<ModUpdateNotice> Notices { get; set; } = new();
}

public static class UpdateChecker
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(2);
    public static readonly TimeSpan MinPerMod = TimeSpan.FromHours(1);
    public static DateTime? NextCheck { get; set; }
    public static event Action? NoticesChanged;

    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static ModUpdateStore Load(GameConfig g) => JsonUtil.Load<ModUpdateStore>(AppPaths.ModUpdates(g.Id));

    private static void Save(GameConfig g, ModUpdateStore s) => JsonUtil.Save(AppPaths.ModUpdates(g.Id), s);

    public static ModUpdateNotice? NoticeFor(ModUpdateStore s, ModEntry m) =>
        s.Notices.FirstOrDefault(n => (n.ModId != Guid.Empty && n.ModId == m.Config.Id) ||
                                      Names.SameText(Library.Plain(n.ModPath), Library.Plain(m.FullPath)));

    public static void Dismiss(GameConfig g, ModEntry m)
    {
        var s = Load(g);
        var n = NoticeFor(s, m);
        if (n == null) return;
        s.Notices.Remove(n);
        Save(g, s);
        NoticesChanged?.Invoke();
    }

    public static void ClearAll(GameConfig g)
    {
        Save(g, new ModUpdateStore());
        NoticesChanged?.Invoke();
    }

    public static async Task<int> Check(GameConfig g, IEnumerable<ModEntry> mods, bool force, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var store = Load(g);
            var found = 0;
            foreach (var m in mods.ToList())
            {
                ct.ThrowIfCancellationRequested();
                var gbId = GameBanana.ParseModId(m.Config.ModUrl);
                if (gbId == null) continue;
                var last = m.Config.LastChecked;
                if (!force && last != null && DateTime.Now - last < MinPerMod) continue;
                List<GbFile> files;
                try { files = await GameBanana.GetFiles(gbId, ct); }
                catch (Exception e)
                {
                    Log.Warn($"檢查 {m.DisplayName} 更新失敗：{e.Message}");
                    continue;
                }
                var baseline = last ?? m.Config.DateAdded ?? m.Added;
                var newer = files.Where(f => f.Added > baseline).ToList();
                if (newer.Count > 0)
                {
                    var n = NoticeFor(store, m);
                    if (n == null)
                    {
                        n = new ModUpdateNotice();
                        store.Notices.Add(n);
                    }
                    n.ModId = m.Config.EnsureId();
                    n.ModPath = m.FullPath;
                    n.ModName = m.DisplayName;
                    n.CharacterKey = m.Owner.Key;
                    n.GbModId = gbId;
                    n.Found = DateTime.Now;
                    n.NewFiles = n.NewFiles.Union(newer.Select(f => $"{f.Name}（{f.Added:yyyy/MM/dd}）")).ToList();
                    found++;
                }
                try
                {
                    m.Config.LastChecked = DateTime.Now;
                    m.Config.Save();
                }
                catch { }
                await Task.Delay(800, ct);
            }
            Save(g, store);
            if (found > 0) NoticesChanged?.Invoke();
            return found;
        }
        finally
        {
            Gate.Release();
        }
    }
}
