namespace XXMISkinManager.Core;

public class CategoryConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Folder { get; set; } = "";
}

public class GameConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    public string ModsRoot { get; set; } = "";

    public string ImporterRoot { get; set; } = "";

    public string LaunchMode { get; set; } = "xxmi";

    public string XxmiExe { get; set; } = "";
    public string XxmiImporter { get; set; } = "";
    public bool XxmiNoGui { get; set; } = true;
    public string CustomLaunch { get; set; } = "";

    public string GameProcess { get; set; } = "";

    public List<CategoryConfig> Categories { get; set; } = new();

    public string OthersFolder { get; set; } = "Others";

    public List<string> Pinned { get; set; } = new();
    public string Sort { get; set; } = "name";
    public bool SortDesc { get; set; }
    public string? CategoryFilter { get; set; }

    public string GroupBy { get; set; } = "none";
    public bool AutoSyncPreferences { get; set; }
    public bool ShowFolderColumn { get; set; } = true;
    public string DetailView { get; set; } = "list";
    public double GalleryWidth { get; set; } = 240;
    public string ModSort { get; set; } = "name";
    public bool ModSortDesc { get; set; }
}

public class AppSettings
{
    public List<GameConfig> Games { get; set; } = new();
    public string? CurrentGameId { get; set; }
    public bool AutoF10 { get; set; }
    public string Theme { get; set; } = "Dark";
    public bool RememberWindowSize { get; set; } = true;
    public bool RememberWindowPosition { get; set; }
    public int WindowWidth { get; set; } = 1440;
    public int WindowHeight { get; set; } = 900;
    public int WindowX { get; set; } = int.MinValue;
    public int WindowY { get; set; } = int.MinValue;
    public bool UpdateCheckEnabled { get; set; } = true;
    public double CacheLimitGb { get; set; } = 5;

    public string ZipEncoding { get; set; } = "auto";

    public bool WelcomeDone { get; set; }
}

public static class Settings
{
    private static readonly object Lock = new();
    public static AppSettings Current { get; private set; } = JsonUtil.Load<AppSettings>(AppPaths.Settings);

    public static event Action? GameChanged;

    public static void Save()
    {
        lock (Lock) JsonUtil.Save(AppPaths.Settings, Current);
    }

    public static GameConfig? Game =>
        Current.Games.FirstOrDefault(g => g.Id == Current.CurrentGameId) ?? Current.Games.FirstOrDefault();

    public static GameConfig RequireGame => Game ?? throw new UserError("請先到「設定」新增遊戲");

    public static void SelectGame(string id)
    {
        if (Current.CurrentGameId == id) return;
        Current.CurrentGameId = id;
        Save();
        GameChanged?.Invoke();
    }

    public static void RaiseGameChanged() => GameChanged?.Invoke();

    public static string NewGameId(string name)
    {
        var baseId = Names.Safe(name).ToLowerInvariant();
        var id = baseId;
        var n = 2;
        while (Current.Games.Any(g => g.Id == id)) id = $"{baseId}_{n++}";
        return id;
    }

    public static List<CategoryConfig> FlatLayout() =>
        [new CategoryConfig { Id = "chars", Name = "角色", Folder = "" }];

    public static List<CategoryConfig> JasmLayout() =>
    [
        new() { Id = "Character", Name = "角色", Folder = "Character" },
        new() { Id = "NPC", Name = "NPC", Folder = "NPC" },
        new() { Id = "Object", Name = "物件", Folder = "Object" },
        new() { Id = "Weapon", Name = "武器", Folder = "Weapon" },
    ];

    public static string JasmCategoryName(string folder) => folder.ToLowerInvariant() switch
    {
        "character" => "角色",
        "npc" => "NPC",
        "object" => "物件",
        "weapon" => "武器",
        "gliders" => "滑翔翼",
        "ui" => "介面",
        "custom" => "自訂",
        _ => folder,
    };
}
