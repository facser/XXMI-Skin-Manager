using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XXMISkinManager.Core;

public static class AppPaths
{
    public static readonly string ExeDir =
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    public static readonly string Data = Path.Combine(ExeDir, "XSM_Data");

    public static string Settings => Path.Combine(Data, "settings.json");
    public static string Commands => Path.Combine(Data, "commands.json");
    public static string Logs => Path.Combine(Data, "Logs");
    public static string Cache => Path.Combine(Data, "Cache");
    public static string DownloadCache => Path.Combine(Cache, "GameBanana");
    public static string ExtractTemp => Path.Combine(Cache, "Extract");

    public static string GameDir(string gameId) => Path.Combine(Data, "Games", Names.Safe(gameId));
    public static string Trash(string gameId) => Path.Combine(GameDir(gameId), "Trash");
    public static string Presets(string gameId) => Path.Combine(GameDir(gameId), "Presets");
    public static string ModUpdates(string gameId) => Path.Combine(GameDir(gameId), "mod_updates.json");
}

public static class Log
{
    private static readonly object Lock = new();

    private static void Write(string level, string msg)
    {
        try
        {
            lock (Lock)
            {
                Directory.CreateDirectory(AppPaths.Logs);
                File.AppendAllText(Path.Combine(AppPaths.Logs, $"log_{DateTime.Now:yyyyMMdd}.txt"),
                    $"[{DateTime.Now:HH:mm:ss}] {level} {msg}\n");
            }
        }
        catch {  }
    }

    public static void Info(string msg) => Write("INFO ", msg);
    public static void Warn(string msg) => Write("WARN ", msg);
    public static void Error(Exception e, string? context = null) => Write("ERROR", (context != null ? context + "\n" : "") + e);

    public static string TodayFile => Path.Combine(AppPaths.Logs, $"log_{DateTime.Now:yyyyMMdd}.txt");
}

public static class JsonUtil
{
    public static readonly JsonSerializerOptions Opt = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonDocumentOptions DocOpt = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static void WriteText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, true);
    }

    public static T Load<T>(string path) where T : new()
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Opt) ?? new T();
        }
        catch (Exception e) { Log.Error(e, "讀取 " + path); }
        return new T();
    }

    public static void Save<T>(string path, T obj) => WriteText(path, JsonSerializer.Serialize(obj, Opt));

    public static JsonObject ReadObject(string path)
    {
        try
        {
            if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path), null, DocOpt) is JsonObject o) return o;
        }
        catch (Exception e) { Log.Warn($"JSON 格式錯誤：{path}：{e.Message}"); }
        return new JsonObject();
    }

    public static JsonNode? ParseOrNull(string text)
    {
        try { return JsonNode.Parse(text, null, DocOpt); }
        catch { return null; }
    }

    public static void WriteObject(string path, JsonNode node) => WriteText(path, node.ToJsonString(Opt));

    public static string? Str(this JsonNode? o, string key)
    {
        try
        {
            var v = (o as JsonObject)?[key];
            if (v is JsonValue jv)
            {
                if (jv.TryGetValue<string>(out var s)) return s;
                return jv.ToString();
            }
        }
        catch { }
        return null;
    }

    public static int? Int(this JsonNode? o, string key)
    {
        try
        {
            if ((o as JsonObject)?[key] is JsonValue jv)
            {
                if (jv.TryGetValue<int>(out var i)) return i;
                if (jv.TryGetValue<long>(out var l)) return (int)l;
                if (jv.TryGetValue<double>(out var d)) return (int)d;
                if (jv.TryGetValue<string>(out var s) && int.TryParse(s, out var p)) return p;
            }
        }
        catch { }
        return null;
    }

    public static bool? Bool(this JsonNode? o, string key)
    {
        try
        {
            if ((o as JsonObject)?[key] is JsonValue jv)
            {
                if (jv.TryGetValue<bool>(out var b)) return b;
                if (jv.TryGetValue<string>(out var s) && bool.TryParse(s, out var p)) return p;
            }
        }
        catch { }
        return null;
    }

    public static List<string> StrList(this JsonNode? o, string key)
    {
        var res = new List<string>();
        if ((o as JsonObject)?[key] is JsonArray a)
            foreach (var x in a)
            {
                var s = x is JsonValue v && v.TryGetValue<string>(out var str) ? str : x?.ToString();
                if (!string.IsNullOrWhiteSpace(s)) res.Add(s!);
            }
        return res;
    }

    public static JsonArray ToArray(IEnumerable<string> items) =>
        new(items.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
}

public static class Names
{
    private static readonly Regex Bad = new(@"[<>:""/\\|?*\x00-\x1f]");

    public static string Safe(string? name)
    {
        var s = Bad.Replace(name ?? "", "_").Trim().Trim('.').Trim();
        if (s.Length == 0) throw new UserError("名稱無效");
        return s;
    }

    public static string Folder(string? name)
    {
        if (string.IsNullOrEmpty(name) || name is "." or ".." || name.IndexOfAny(['/', '\\', ':']) >= 0)
            throw new UserError("資料夾名稱無效");
        return name;
    }

    public static bool SameText(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024:0.#} MB";
        return $"{bytes / 1024.0 / 1024 / 1024:0.##} GB";
    }
}

public class UserError(string message) : Exception(message);

public static class FileOps
{
    public static readonly string[] ImageExt =
        [".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".svg"];

    public static bool IsImage(string path) => ImageExt.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static void CopyDir(string src, string dst, Func<string, bool>? include = null, bool overwrite = true)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.EnumerateFiles(src))
        {
            var n = Path.GetFileName(f);
            if (include != null && !include(n)) continue;
            var t = Path.Combine(dst, n);
            if (!overwrite && File.Exists(t)) continue;
            File.Copy(f, t, true);
        }
        foreach (var d in Directory.EnumerateDirectories(src))
        {
            var n = Path.GetFileName(d);
            if (include != null && !include(n)) continue;
            CopyDir(d, Path.Combine(dst, n), include, overwrite);
        }
    }

    public static void MoveDir(string src, string dst)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        if (Names.SameText(Path.GetPathRoot(Path.GetFullPath(src)), Path.GetPathRoot(Path.GetFullPath(dst))))
        {
            try
            {
                Directory.Move(src, dst);
                return;
            }
            catch (IOException) when (!Directory.Exists(dst))
            {
                throw new UserError("資料夾正在被其他程式使用（例如檔案總管開著它，或遊戲鎖住檔案），請關閉後再試：\n" + src);
            }
        }
        CopyDir(src, dst);
        Directory.Delete(src, true);
    }

    public static long DirSize(string dir)
    {
        try
        {
            return new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        }
        catch { return 0; }
    }

    public static string UniqueDir(string parent, string name, string disabledPrefix = "DISABLED_")
    {
        var safe = Names.Safe(name);
        var dest = Path.Combine(parent, safe);
        var n = 2;
        while (Directory.Exists(dest) || Directory.Exists(Path.Combine(parent, disabledPrefix + Path.GetFileName(dest))))
            dest = Path.Combine(parent, $"{safe}_{n++}");
        return dest;
    }

    public static bool IsInside(string path, string parent)
    {
        var p = Path.GetFullPath(path).TrimEnd('\\') + "\\";
        var r = Path.GetFullPath(parent).TrimEnd('\\') + "\\";
        return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }
}
