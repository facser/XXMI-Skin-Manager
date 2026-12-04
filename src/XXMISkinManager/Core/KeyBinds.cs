using System.Text;
using System.Text.RegularExpressions;

namespace XXMISkinManager.Core;

public sealed class KeyState
{
    public string Value { get; set; } = "";
    public string Note { get; set; } = "";
    public string ParentId { get; set; } = "";
}

public sealed class KeyBind
{
    public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Back { get; set; } = "";
    public string RawKey { get; set; } = "";
    public string RawBack { get; set; } = "";
    public string Note { get; set; } = "";
    public List<KeyState> States { get; set; } = new();
    public List<(string File, string Section)> Targets { get; set; } = new();
}

public static class KeyBinds
{
    private static readonly HashSet<string> Mouse = new(StringComparer.OrdinalIgnoreCase)
        { "VK_LBUTTON", "VK_RBUTTON", "VK_MBUTTON", "VK_XBUTTON1", "VK_XBUTTON2" };

    private static readonly Dictionary<string, string> Mods = new(StringComparer.OrdinalIgnoreCase)
        { ["ctrl"] = "Ctrl", ["alt"] = "Alt", ["shift"] = "Shift", ["window"] = "Win" };

    private static readonly Dictionary<string, string> KeyNames = new()
    {
        ["LEFT"] = "Left", ["RIGHT"] = "Right", ["UP"] = "Up", ["DOWN"] = "Down", ["SPACE"] = "Space",
        ["RETURN"] = "Enter", ["ESCAPE"] = "Esc", ["TAB"] = "Tab", ["BACK"] = "Backspace", ["DELETE"] = "Delete",
        ["INSERT"] = "Insert", ["HOME"] = "Home", ["END"] = "End", ["PRIOR"] = "PageUp", ["NEXT"] = "PageDown",
        ["CAPITAL"] = "CapsLock", ["OEM_COMMA"] = ",", ["OEM_PERIOD"] = ".", ["OEM_MINUS"] = "-", ["OEM_PLUS"] = "=",
        ["OEM_1"] = ";", ["OEM_2"] = "/", ["OEM_3"] = "`", ["OEM_4"] = "[", ["OEM_5"] = "\\", ["OEM_6"] = "]",
        ["OEM_7"] = "'", ["MULTIPLY"] = "Num *", ["ADD"] = "Num +", ["SUBTRACT"] = "Num -", ["DIVIDE"] = "Num /",
        ["DECIMAL"] = "Num .",
    };

    private static string KeyToken(string t)
    {
        var u = t.ToUpperInvariant();
        if (u.StartsWith("VK_")) u = u[3..];
        if (KeyNames.TryGetValue(u, out var n)) return n;
        if (u.StartsWith("NUMPAD") && u.Length > 6 && u[6..].All(char.IsDigit)) return "Num " + u[6..];
        return u;
    }

    public static string Pretty(string raw)
    {
        var parts = new List<string>();
        foreach (var t in raw.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (t.StartsWith("no_", StringComparison.OrdinalIgnoreCase)) continue;
            parts.Add(Mods.TryGetValue(t, out var m) ? m : KeyToken(t));
        }
        return string.Join(" + ", parts);
    }

    private static string Legacy(string raw) => string.Join(" + ", raw.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(t => !t.StartsWith("no_", StringComparison.OrdinalIgnoreCase))
        .Select(t => Mods.TryGetValue(t, out var m) ? m : t.StartsWith("VK_", StringComparison.OrdinalIgnoreCase) ? t[3..] : t));

    public static List<string> IniFiles(string modDir, ModConfig cfg)
    {
        if (cfg.IgnoreIni) return new List<string>();
        if (cfg.IniFullPath != null) return [cfg.IniFullPath];
        try
        {
            return Directory.EnumerateFiles(modDir, "*.ini", SearchOption.AllDirectories)
                .Where(f =>
                {
                    var rel = Path.GetRelativePath(modDir, f);
                    if (Names.SameText(Path.GetFileName(f), "desktop.ini")) return false;
                    return !rel.Split('\\', '/').Any(seg => seg.StartsWith("DISABLED", StringComparison.OrdinalIgnoreCase));
                })
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch { return new List<string>(); }
    }

    private sealed class Sec
    {
        public string File = "", Section = "", Key = "", Back = "", Type = "";
        public List<string> States = new();
    }

    public static List<KeyBind> Parse(ModEntry m) => Parse(m.FullPath, m.Config);

    public static List<KeyBind> Parse(string modDir, ModConfig cfg)
    {
        var notes = LoadNotes(modDir);
        var secs = new List<Sec>();
        foreach (var ini in IniFiles(modDir, cfg))
        {
            var rel = Path.GetRelativePath(modDir, ini).Replace('\\', '/');
            Sec? cur = null;
            string[] lines;
            try { lines = File.ReadAllLines(ini, Encoding.UTF8); }
            catch { continue; }
            foreach (var line in lines)
            {
                var t = line.Split(';')[0].Trim();
                if (t.Length == 0) continue;
                if (t.StartsWith('['))
                {
                    var name = t.Trim('[', ']', ' ');
                    cur = name.StartsWith("key", StringComparison.OrdinalIgnoreCase)
                        ? new Sec { File = rel, Section = name }
                        : null;
                    if (cur != null) secs.Add(cur);
                }
                else if (cur != null && t.Contains('='))
                {
                    var i = t.IndexOf('=');
                    var k = t[..i].Trim();
                    var v = t[(i + 1)..].Trim();
                    switch (k.ToLowerInvariant())
                    {
                        case "key": cur.Key = v; break;
                        case "back": cur.Back = v; break;
                        case "type": cur.Type = v; break;
                        default:
                            if (k.StartsWith('$'))
                            {
                                var vals = v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                                if (vals.Count > cur.States.Count) cur.States = vals;
                            }
                            break;
                    }
                }
            }
        }

        var res = new List<KeyBind>();
        var seen = new Dictionary<string, KeyBind>();
        foreach (var e in secs)
        {
            if (e.Key.Length == 0) continue;
            if ((e.Key + " " + e.Back).Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(Mouse.Contains)) continue;
            var key = Pretty(e.Key);
            var back = Pretty(e.Back);
            var id = $"{key}|{back}";
            var legacy = $"{Legacy(e.Key)}|{Legacy(e.Back)}";
            var states = Names.SameText(e.Type, "cycle") && e.States.Count > 1 ? e.States : new List<string>();
            List<KeyState> MakeStates() => states.Select(v => new KeyState
            {
                Value = v, ParentId = id, Note = notes.GetValueOrDefault($"{id}#{v}") ?? "",
            }).ToList();

            if (seen.TryGetValue(id, out var exist))
            {
                exist.Targets.Add((e.File, e.Section));
                if (states.Count > exist.States.Count) exist.States = MakeStates();
                continue;
            }
            var item = new KeyBind
            {
                Id = id, Key = key, Back = back, RawKey = e.Key, RawBack = e.Back,
                Note = notes.GetValueOrDefault(id) ?? notes.GetValueOrDefault(legacy) ?? notes.GetValueOrDefault($"{e.File}|{e.Section}") ?? "",
                States = MakeStates(),
            };
            item.Targets.Add((e.File, e.Section));
            seen[id] = item;
            res.Add(item);
        }
        return res;
    }

    private static Dictionary<string, string> LoadNotes(string modDir) => ModExtras.Load(modDir).KeyNotes;

    private static void SaveNotes(string modDir, Dictionary<string, string> notes)
    {
        var x = ModExtras.Load(modDir);
        x.KeyNotes = notes;
        x.Save();
    }

    public static void SetNote(ModEntry m, string id, string text)
    {
        var notes = LoadNotes(m.FullPath);
        if (string.IsNullOrWhiteSpace(text)) notes.Remove(id);
        else notes[id] = text.Trim();
        SaveNotes(m.FullPath, notes);
    }

    public static void SetKey(ModEntry m, string id, string field, string value)
    {
        value = value.Trim();
        if (field is not ("key" or "back") || value.Length == 0 || Regex.IsMatch(value, "[;\r\n]"))
            throw new UserError("按鍵內容無效（不可為空，也不可包含分號）");
        var item = Parse(m).FirstOrDefault(k => k.Id == id) ?? throw new UserError("找不到這個按鍵，請重新整理");
        foreach (var (file, section) in item.Targets)
            EditIni(Path.Combine(m.FullPath, file.Replace('/', '\\')), section, field, value);

        var notes = LoadNotes(m.FullPath);
        var nw = field == "key" ? $"{Pretty(value)}|{item.Back}" : $"{item.Key}|{Pretty(value)}";
        if (nw != id)
        {
            foreach (var nk in notes.Keys.Where(k => k == id || k.StartsWith(id + "#")).ToList())
            {
                notes[nw + nk[id.Length..]] = notes[nk];
                notes.Remove(nk);
            }
            SaveNotes(m.FullPath, notes);
        }
    }

    private static readonly Encoding Latin1 = Encoding.Latin1;

    private static void EditIni(string path, string section, string field, string value)
    {
        var raw = File.ReadAllBytes(path);
        var text = Latin1.GetString(raw);
        var lines = SplitKeepEnds(text);
        string? cur = null;
        var hit = false;
        var rx = new Regex(@"^(\s*" + Regex.Escape(field) + @"\s*=\s*)(.*?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var valueLatin = Latin1.GetString(Encoding.UTF8.GetBytes(value));
        for (var i = 0; i < lines.Count; i++)
        {
            var ln = lines[i];
            var t = ln.Trim();
            if (t.StartsWith("ï»¿")) t = t[3..].Trim();
            if (t.StartsWith('['))
            {
                var sec = t.Split(';')[0].Trim().Trim('[', ']', ' ');
                cur = Encoding.UTF8.GetString(Latin1.GetBytes(sec)).ToLowerInvariant();
                continue;
            }
            if (cur != section.ToLowerInvariant()) continue;
            var body = ln.TrimEnd('\r', '\n');
            var end = ln[body.Length..];
            var semi = body.IndexOf(';');
            var content = semi >= 0 ? body[..semi] : body;
            var comment = semi >= 0 ? body[semi..] : "";
            var mt = rx.Match(content);
            if (mt.Success)
            {
                lines[i] = mt.Groups[1].Value + valueLatin + (comment.Length > 0 ? " " + comment : "") + end;
                hit = true;
            }
        }
        if (!hit) throw new UserError($"在 {Path.GetFileName(path)} 的 [{section}] 找不到 {field}");
        var bak = path + ".xsm_bak";
        if (!File.Exists(bak)) File.WriteAllBytes(bak, raw);
        File.WriteAllBytes(path, Latin1.GetBytes(string.Concat(lines)));
    }

    private static List<string> SplitKeepEnds(string s)
    {
        var res = new List<string>();
        var start = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '\n')
            {
                res.Add(s[start..(i + 1)]);
                start = i + 1;
            }
            else if (s[i] == '\r' && (i + 1 >= s.Length || s[i + 1] != '\n'))
            {
                res.Add(s[start..(i + 1)]);
                start = i + 1;
            }
        }
        if (start < s.Length) res.Add(s[start..]);
        return res;
    }
}
