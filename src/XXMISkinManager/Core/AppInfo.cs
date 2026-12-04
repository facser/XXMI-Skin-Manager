using System.Reflection;

namespace XXMISkinManager.Core;

public static class AppInfo
{
    public const string Name = "XXMI Skin Manager";
    public const string ShortName = "XSM";

    public const string RepoUrl = "https://github.com/facser/XXMI-Skin-Manager";

    public const string JasmUrl = "https://github.com/Jorixon/JASM";
    public const string XxmiUrl = "https://github.com/SpectrumQT/XXMI-Launcher";

    public static string Version
    {
        get
        {
            var v = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            var plus = v.IndexOf('+');
            return plus >= 0 ? v[..plus] : v;
        }
    }

    public static string UserAgent => $"XXMISkinManager/{Version}";
}
