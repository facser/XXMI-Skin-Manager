using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json.Nodes;

namespace XXMISkinManager.Core;

public sealed record XxmiImporterInfo(string Id, string Game, string[] Processes);

public static class Xxmi
{
    public static readonly XxmiImporterInfo[] Importers =
    [
        new("EFMI", "明日方舟：終末地", ["Endfield.exe"]),
        new("GIMI", "原神", ["GenshinImpact.exe", "YuanShen.exe"]),
        new("SRMI", "崩壞：星穹鐵道", ["StarRail.exe"]),
        new("WWMI", "鳴潮", ["Client-Win64-Shipping.exe", "Wuthering Waves.exe"]),
        new("ZZMI", "絕區零", ["ZenlessZoneZero.exe", "ZenlessZoneZeroBeta.exe"]),
        new("HIMI", "崩壞3rd", ["BH3.exe"]),
    ];

    public const string ConfigName = "XXMI Launcher Config.json";

    public static XxmiImporterInfo? Info(string? id) => Importers.FirstOrDefault(i => Names.SameText(i.Id, id));

    public static string? FindLauncher()
    {
        var candidates = new List<string>();
        foreach (var basePath in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                 })
        {
            if (string.IsNullOrEmpty(basePath)) continue;
            candidates.Add(Path.Combine(basePath, "XXMI Launcher", "Resources", "Bin", "XXMI Launcher.exe"));
            candidates.Add(Path.Combine(basePath, "XXMI Launcher", "XXMI Launcher.exe"));
        }
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            candidates.Add(Path.Combine(drive.RootDirectory.FullName, "XXMI Launcher", "Resources", "Bin", "XXMI Launcher.exe"));
            candidates.Add(Path.Combine(drive.RootDirectory.FullName, "XXMI", "Resources", "Bin", "XXMI Launcher.exe"));
        }
        return candidates.FirstOrDefault(p => File.Exists(p));
    }

    public static string? RootOf(string exe)
    {
        if (string.IsNullOrWhiteSpace(exe)) return null;
        var dir = Path.GetDirectoryName(exe);
        for (var i = 0; i < 4 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir, ConfigName))) return dir;
            dir = Path.GetDirectoryName(dir);
        }
        var bin = Path.GetDirectoryName(exe);
        if (bin != null && Names.SameText(Path.GetFileName(bin), "Bin"))
        {
            var res = Path.GetDirectoryName(bin);
            if (res != null && Names.SameText(Path.GetFileName(res), "Resources")) return Path.GetDirectoryName(res);
        }
        return Path.GetDirectoryName(exe);
    }

    public static string? ImporterFolder(string exe, string importer)
    {
        var root = RootOf(exe);
        if (root == null) return null;
        var cfg = JsonUtil.ReadObject(Path.Combine(root, ConfigName));
        var node = (cfg["Importers"] as JsonObject)?[importer] as JsonObject;
        var folder = node?["Importer"].Str("importer_folder");
        try
        {
            if (!string.IsNullOrWhiteSpace(folder))
            {
                var p = Path.IsPathRooted(folder) ? folder : Path.Combine(root, folder);
                return Path.GetFullPath(p).TrimEnd('\\', '/');
            }
        }
        catch { }
        var def = Path.Combine(root, importer);
        return Directory.Exists(def) ? def : null;
    }

    public static (string? Importer, string? Mods) Detect(string exe, string importer)
    {
        var imp = ImporterFolder(exe, importer);
        if (imp == null) return (null, null);
        var mods = Path.Combine(imp, "Mods");
        return (imp, Directory.Exists(mods) ? mods : null);
    }

    public static void Launch(GameConfig g)
    {
        switch (g.LaunchMode)
        {
            case "xxmi":
            {
                if (string.IsNullOrWhiteSpace(g.XxmiExe) || !File.Exists(g.XxmiExe))
                    throw new UserError("找不到 XXMI Launcher.exe，請到「設定 → 遊戲」指定位置");
                if (string.IsNullOrWhiteSpace(g.XxmiImporter)) throw new UserError("請先在遊戲設定中選擇模型匯入器（例如 EFMI）");
                var args = (g.XxmiNoGui ? "--nogui " : "") + "--xxmi " + g.XxmiImporter;
                Process.Start(new ProcessStartInfo(g.XxmiExe, args)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(g.XxmiExe) ?? "",
                });
                break;
            }
            case "custom":
            {
                var cmd = g.CustomLaunch.Trim();
                if (cmd.Length == 0) throw new UserError("此遊戲尚未設定啟動指令");
                var unq = cmd.Trim('"');
                if (File.Exists(unq))
                    Process.Start(new ProcessStartInfo(unq) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(unq) ?? "" });
                else
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c " + cmd) { CreateNoWindow = true, UseShellExecute = false });
                break;
            }
            default:
                throw new UserError("此遊戲沒有設定啟動方式");
        }
    }

    public static string[] ProcessNames(GameConfig g)
    {
        if (!string.IsNullOrWhiteSpace(g.GameProcess))
            return g.GameProcess.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Info(g.XxmiImporter)?.Processes ?? Array.Empty<string>();
    }

    public static Process? FindGame(GameConfig g)
    {
        foreach (var n in ProcessNames(g))
        {
            var name = Path.GetFileNameWithoutExtension(n);
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero) return p;
                }
                catch { }
            }
        }
        return null;
    }
}

public static class GameInput
{
    [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    public static bool IsAdmin
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    public static bool SendF10(GameConfig? g, IntPtr returnTo)
    {
        var game = g == null ? null : Xxmi.FindGame(g);
        if (game != null)
        {
            var h = game.MainWindowHandle;
            if (IsIconic(h)) ShowWindow(h, 9);
            SetForegroundWindow(h);
            Thread.Sleep(180);
        }
        var scan = (byte)MapVirtualKey(0x79, 0);
        keybd_event(0x79, scan, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        keybd_event(0x79, scan, 2, UIntPtr.Zero);
        if (game != null && returnTo != IntPtr.Zero)
        {
            Thread.Sleep(250);
            SetForegroundWindow(returnTo);
        }
        return game != null;
    }

    public static void RestartAsAdmin()
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
        Environment.Exit(0);
    }
}
