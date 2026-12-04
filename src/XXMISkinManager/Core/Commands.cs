using System.Diagnostics;
using System.Text;

namespace XXMISkinManager.Core;

public class CommandDef
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Exe { get; set; } = "";
    public string WorkDir { get; set; } = "";
    public string Args { get; set; } = "";
    public bool RunAsAdmin { get; set; }
    public bool UseShellExecute { get; set; }
    public bool CreateWindow { get; set; }
    public bool KillOnExit { get; set; }

    public const string Target = "{{TargetPath}}";
    public bool NeedsTarget => (Exe + Args + WorkDir).Contains(Target, StringComparison.OrdinalIgnoreCase);
    public string FullCommand => $"\"{Exe}\" {Args}".Trim();
}

public class CommandStore
{
    public List<CommandDef> Commands { get; set; } = new();
}

public sealed class RunningCommand
{
    public required CommandDef Def { get; init; }
    public required Process Process { get; init; }
    public string? TargetPath { get; init; }
    public DateTime Started { get; } = DateTime.Now;
    public StringBuilder Output { get; } = new();
    public bool CanWriteInput { get; init; }
    public event Action<string>? OutputReceived;
    public event Action? Exited;

    internal void Append(string? line)
    {
        if (line == null) return;
        lock (Output) Output.AppendLine(line);
        OutputReceived?.Invoke(line);
    }

    internal void RaiseExited() => Exited?.Invoke();

    public bool HasExited
    {
        get
        {
            try { return Process.HasExited; }
            catch { return true; }
        }
    }

    public void Write(string text)
    {
        if (!CanWriteInput || HasExited) return;
        Process.StandardInput.WriteLine(text);
        Append("> " + text);
    }

    public void Kill()
    {
        try { if (!HasExited) Process.Kill(true); }
        catch (Exception e) { Log.Warn("結束程序失敗：" + e.Message); }
    }
}

public static class Commands
{
    public static CommandStore Load() => JsonUtil.Load<CommandStore>(AppPaths.Commands);
    public static void Save(CommandStore s) => JsonUtil.Save(AppPaths.Commands, s);

    public static readonly List<RunningCommand> Running = new();
    public static event Action? RunningChanged;

    private static string Fill(string s, string? target) =>
        target == null ? s : s.Replace(CommandDef.Target, target, StringComparison.OrdinalIgnoreCase);

    public static RunningCommand Run(CommandDef def, string? targetPath)
    {
        if (def.NeedsTarget && targetPath == null) throw new UserError("這個指令需要指定資料夾，請在「Mod 總覽」對資料夾執行");
        var exe = Fill(def.Exe, targetPath);
        if (string.IsNullOrWhiteSpace(exe)) throw new UserError("指令沒有設定執行檔");
        var useShell = def.UseShellExecute || def.RunAsAdmin;
        var capture = !useShell && !def.CreateWindow;
        var psi = new ProcessStartInfo(exe, Fill(def.Args, targetPath))
        {
            UseShellExecute = useShell,
            CreateNoWindow = !def.CreateWindow,
            WorkingDirectory = string.IsNullOrWhiteSpace(def.WorkDir)
                ? (Path.GetDirectoryName(exe) ?? "")
                : Fill(def.WorkDir, targetPath),
        };
        if (def.RunAsAdmin) psi.Verb = "runas";
        if (capture)
        {
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
        }
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var rc = new RunningCommand { Def = def, Process = p, TargetPath = targetPath, CanWriteInput = capture };
        if (capture)
        {
            p.OutputDataReceived += (_, e) => rc.Append(e.Data);
            p.ErrorDataReceived += (_, e) => rc.Append(e.Data);
        }
        p.Exited += (_, _) =>
        {
            rc.Append($"--- 程序已結束（代碼 {SafeExitCode(p)}） ---");
            rc.RaiseExited();
            RunningChanged?.Invoke();
        };
        try
        {
            p.Start();
        }
        catch (Exception e)
        {
            throw new UserError("無法執行指令：" + e.Message);
        }
        if (capture)
        {
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
        }
        rc.Append($"--- 執行：{exe} {psi.Arguments} ---");
        lock (Running) Running.Add(rc);
        RunningChanged?.Invoke();
        return rc;
    }

    private static string SafeExitCode(Process p)
    {
        try { return p.ExitCode.ToString(); }
        catch { return "?"; }
    }

    public static void RemoveExited()
    {
        lock (Running) Running.RemoveAll(r => r.HasExited);
        RunningChanged?.Invoke();
    }

    public static void KillOnExit()
    {
        lock (Running)
            foreach (var r in Running.Where(r => r.Def.KillOnExit)) r.Kill();
    }
}
