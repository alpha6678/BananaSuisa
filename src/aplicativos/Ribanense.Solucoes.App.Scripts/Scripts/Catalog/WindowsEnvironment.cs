using Microsoft.Win32;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

/// <summary>
/// Detecta Windows 10 vs 11 pelo build do registro. Os comandos de reparo
/// são os mesmos; só o texto de ajuda muda em alguns scripts.
/// </summary>
public static class WindowsEnvironment
{
    public const int Windows11MinBuild = 22000;

    public static int CurrentBuild
    {
        get
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                string? raw = key?.GetValue("CurrentBuildNumber") as string
                    ?? key?.GetValue("CurrentBuild") as string;
                if (int.TryParse(raw, out int build)) return build;
            }
            catch
            {
                // Sem registro, cai no Environment.
            }

            return Environment.OSVersion.Version.Build;
        }
    }

    public static bool IsWindows11 => CurrentBuild >= Windows11MinBuild;

    public static string DisplayName => IsWindows11 ? "Windows 11" : "Windows 10";

    public static string SearchIndexFileName => IsWindows11 ? "Windows.db" : "Windows.edb";
}
