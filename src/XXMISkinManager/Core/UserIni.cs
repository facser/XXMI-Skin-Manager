namespace XXMISkinManager.Core;

public static class UserIni
{
    public const string FileName = "d3dx_user.ini";

    public static string? IniPath(GameConfig g)
    {
        if (string.IsNullOrWhiteSpace(g.ImporterRoot)) return null;
        return Path.Combine(g.ImporterRoot, FileName);
    }

    public static string Prefix(GameConfig g, ModEntry m)
    {
        var root = Path.GetFullPath(g.ModsRoot).TrimEnd('\\');
        var rootName = root.Split('\\').Last();
        var rel = Path.GetRelativePath(root, Path.Combine(m.Owner.FullPath, Library.Plain(m.Folder)));
        return ("$\\" + rootName + "\\" + rel.Replace('/', '\\') + "\\").ToLowerInvariant();
    }

    private static List<string> ReadLines(string path) =>
        File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();

    private static Dictionary<string, string> Extract(List<string> lines, string prefix)
    {
        var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var kv = line[prefix.Length..].Split('=', 2);
            if (kv.Length != 2) continue;
            res[kv[0].Trim().ToLowerInvariant()] = kv[1].Trim().ToLowerInvariant();
        }
        return res;
    }

    public static Dictionary<string, string> Read(GameConfig g, ModEntry m)
    {
        var p = IniPath(g);
        return p == null ? new() : Extract(ReadLines(p), Prefix(g, m));
    }

    public static int SaveToMods(GameConfig g, IEnumerable<ModEntry> mods)
    {
        var p = IniPath(g);
        if (p == null || !File.Exists(p)) throw new UserError("找不到 d3dx_user.ini，請確認遊戲設定中的「模型匯入器資料夾」，並至少執行過一次遊戲");
        var lines = ReadLines(p);
        var n = 0;
        foreach (var m in mods.Where(m => m.Enabled))
        {
            m.Config.EnsureId();
            m.Config.Preferences = Extract(lines, Prefix(g, m));
            m.Config.Save();
            n++;
        }
        return n;
    }

    public static int ApplyFromMods(GameConfig g, IEnumerable<ModEntry> mods) =>
        Apply(g, mods.Where(m => m.Enabled).Select(m => (m, m.Config.Preferences)));

    public static int Apply(GameConfig g, IEnumerable<(ModEntry Mod, Dictionary<string, string> Prefs)> items)
    {
        var p = IniPath(g) ?? throw new UserError("請先在遊戲設定中指定「模型匯入器資料夾」");
        var lines = ReadLines(p);
        var ci = lines.FindIndex(l => l.Trim().Equals("[Constants]", StringComparison.OrdinalIgnoreCase));
        if (ci < 0)
        {
            lines.Insert(0, "[Constants]");
            ci = 0;
        }
        var n = 0;
        foreach (var (m, prefs) in items)
        {
            if (prefs.Count == 0) continue;
            var prefix = Prefix(g, m);
            var first = -1;
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    lines.RemoveAt(i);
                    first = i;
                }
            }
            var at = first >= 0 ? first : ci + 1;
            foreach (var (k, v) in prefs.OrderBy(x => x.Key))
                lines.Insert(at++, $"{prefix}{k} = {v}".ToLowerInvariant());
            n++;
        }
        JsonUtil.WriteText(p, string.Join("\r\n", lines) + "\r\n");
        return n;
    }

    public static void Clear(GameConfig g, IEnumerable<ModEntry> mods)
    {
        var p = IniPath(g);
        if (p == null || !File.Exists(p)) return;
        var lines = ReadLines(p);
        var prefixes = mods.Select(m => Prefix(g, m)).ToList();
        lines.RemoveAll(l => prefixes.Any(px => l.StartsWith(px, StringComparison.OrdinalIgnoreCase)));
        JsonUtil.WriteText(p, string.Join("\r\n", lines) + "\r\n");
    }

    public static void ResetMods(IEnumerable<ModEntry> mods)
    {
        foreach (var m in mods)
        {
            if (m.Config.Preferences.Count == 0) continue;
            m.Config.Preferences = new();
            m.Config.Save();
        }
    }
}
