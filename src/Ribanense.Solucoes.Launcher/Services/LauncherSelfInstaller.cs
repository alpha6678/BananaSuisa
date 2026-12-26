using System.Diagnostics;
using System.IO;
using Ribanense.Solucoes.Launcher.Configuration;
using Ribanense.Solucoes.PluginSDK;
using Ribanense.Solucoes.PluginSDK.Manifest;
using Ribanense.Solucoes.PluginSDK.Payload;

namespace Ribanense.Solucoes.Launcher.Services;

public sealed record LauncherDeploymentResult(bool Success, string? Error, bool ShutdownRequested);

/// <summary>
/// Instala esta cópia em %LOCALAPPDATA%\Programs, gera uma cópia portátil
/// ou remove o registro e os atalhos. O processo novo sobe com --post-update
/// para esperar o mutex desta instância.
/// </summary>
public sealed class LauncherSelfInstaller
{
    private readonly InstallRegistrationService _registration;

    public LauncherSelfInstaller(IInstallRegistration? registration = null)
    {
        _registration = new InstallRegistrationService(registration ?? new WindowsInstallRegistration());
    }

    /// <summary>
    /// Depois que o exe único se atualiza, o bootstrap abre a pasta
    /// <c>runtime\&lt;versão&gt;</c>. A cópia instalada em Programs e o atalho
    /// ainda apontam para a versão antiga. Recoloca a pasta nova em Programs
    /// e reabre de lá.
    /// </summary>
    public bool TryPromoteRuntimeCopyToInstall()
    {
        DeploymentContext deployment = LauncherConfig.Deployment;
        if (deployment.Mode == DeploymentMode.Portable)
            return false;

        string installDir = DeploymentLayout.DefaultInstallDirectory;
        if (!Directory.Exists(installDir))
            return false;

        string runtimeRoot = Path.Combine(DeploymentLayout.DefaultDataRoot, "runtime");
        if (!IsUnderDirectory(deployment.InstallDirectory, runtimeRoot))
            return false;

        if (PathsEqual(deployment.InstallDirectory, installDir))
            return false;

        string? currentVersion = ReadManifestVersion(deployment.InstallDirectory) ?? AppVersion.ForEntry();
        string? installedVersion = ReadManifestVersion(installDir);
        string installExe = Path.Combine(installDir, DeploymentLayout.LauncherExecutableName);
        bool missing = !File.Exists(installExe);
        bool older = installedVersion is null ||
            SemVerLoose.Compare(currentVersion, installedVersion) > 0;

        if (!missing && !older)
        {
            return File.Exists(installExe) && StartPostUpdate(installExe, Environment.ProcessId);
        }

        LauncherDeploymentResult result = InstallFrom(
            deployment.InstallDirectory,
            deployment.ExecutablePath,
            Environment.ProcessId);
        return result.Success && result.ShutdownRequested;
    }

    public LauncherDeploymentResult InstallHere()
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            return new LauncherDeploymentResult(false, "Executável atual não encontrado.", false);

        string sourceDir = PayloadSource.ResolveDirectory(exe);
        return InstallFrom(sourceDir, exe, Environment.ProcessId);
    }

    /// <summary>
    /// Instala a pasta <paramref name="sourceDir"/> (já extraída, por exemplo pelo
    /// exe único ou pelo setup). Aceita também um <c>.zip</c> do payload, que é
    /// extraído antes da cópia.
    /// </summary>
    public LauncherDeploymentResult InstallFrom(string sourceDir, string currentExe, int currentPid)
    {
        if (string.IsNullOrWhiteSpace(sourceDir))
            return new LauncherDeploymentResult(false, "Origem da instalação não informada.", false);

        if (File.Exists(sourceDir) && sourceDir.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            string extracted = Path.Combine(Path.GetTempPath(), "Ribanense", "install-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                PayloadApplier.ExtractZip(File.ReadAllBytes(sourceDir), extracted);
            }
            catch (Exception ex)
            {
                return new LauncherDeploymentResult(false, $"Falha ao abrir o zip do launcher: {ex.Message}", false);
            }

            LauncherDeploymentResult result = InstallFrom(extracted, currentExe, currentPid);
            try { Directory.Delete(extracted, recursive: true); } catch { }
            return result;
        }

        if (!Directory.Exists(sourceDir))
            return new LauncherDeploymentResult(false, $"Pasta do launcher não encontrada: {sourceDir}", false);

        string destination = DeploymentLayout.DefaultInstallDirectory;
        if (!PathsEqual(sourceDir, destination))
        {
            try
            {
                if (Directory.Exists(destination))
                    Directory.Delete(destination, recursive: true);
                PayloadApplier.CopyDeployment(sourceDir, destination);
            }
            catch (Exception ex)
            {
                return new LauncherDeploymentResult(false, $"Falha ao copiar o launcher: {ex.Message}", false);
            }
        }

        string entry = ResolveEntry(destination, currentExe);
        if (!File.Exists(entry))
        {
            return new LauncherDeploymentResult(false,
                "A cópia instalada não tem executável. Baixe a versão mais recente e tente de novo.", false);
        }

        EnsurePayloadManifest(destination);

        try
        {
            _registration.RegisterLauncher(destination, entry, AppVersion.ForEntry());
        }
        catch (Exception ex)
        {
            return new LauncherDeploymentResult(false, $"Falha ao registrar a instalação: {ex.Message}", false);
        }

        if (PathsEqual(sourceDir, destination))
            return new LauncherDeploymentResult(true, null, false);

        if (!StartPostUpdate(entry, currentPid))
            return new LauncherDeploymentResult(false, "A cópia foi instalada, mas não abriu.", false);

        return new LauncherDeploymentResult(true, null, true);
    }

    public LauncherDeploymentResult MakePortable(string destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
            return new LauncherDeploymentResult(false, "Escolha uma pasta para a cópia portátil.", false);

        string? exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            return new LauncherDeploymentResult(false, "Executável atual não encontrado.", false);

        string sourceDir = PayloadSource.ResolveDirectory(exe);
        if (PathsEqual(sourceDir, destination))
        {
            File.WriteAllText(Path.Combine(destination, PayloadManifest.PortableMarkerFileName), "1");
            if (!StartPostUpdate(exe, Environment.ProcessId))
                return new LauncherDeploymentResult(false, "A pasta foi marcada como portátil, mas a cópia não reabriu.", false);
            return new LauncherDeploymentResult(true, null, true);
        }

        try
        {
            Directory.CreateDirectory(destination);
            PayloadApplier.CopyDeployment(sourceDir, destination);
            File.WriteAllText(Path.Combine(destination, PayloadManifest.PortableMarkerFileName), "1");
            CopyIfMissing(
                LauncherConfig.LauncherDataRoot,
                Path.Combine(destination, "dados"));
            CopyIfMissing(
                LauncherConfig.AplicativosRoot,
                Path.Combine(destination, "aplicativos"));
        }
        catch (Exception ex)
        {
            return new LauncherDeploymentResult(false, $"Falha ao preparar a cópia portátil: {ex.Message}", false);
        }

        string entry = ResolveEntry(destination, exe);
        if (!File.Exists(entry) || !StartPostUpdate(entry, Environment.ProcessId))
            return new LauncherDeploymentResult(false, "A pasta portátil foi criada, mas a cópia não abriu.", false);

        return new LauncherDeploymentResult(true, null, true);
    }

    public LauncherDeploymentResult Uninstall()
    {
        DeploymentContext deployment = LauncherConfig.Deployment;
        try
        {
            _registration.UnregisterLauncher();
        }
        catch
        {
            // o apagamento dos arquivos ainda segue
        }

        if (deployment.Mode == DeploymentMode.Installed)
        {
            ScheduleDelete(deployment.InstallDirectory);
            return new LauncherDeploymentResult(true, null, true);
        }

        if (deployment.Mode == DeploymentMode.Portable)
        {
            try
            {
                string flag = Path.Combine(deployment.InstallDirectory, PayloadManifest.PortableMarkerFileName);
                if (File.Exists(flag)) File.Delete(flag);
            }
            catch (Exception ex)
            {
                return new LauncherDeploymentResult(false, ex.Message, false);
            }

            return new LauncherDeploymentResult(true, null, true);
        }

        return new LauncherDeploymentResult(false,
            "Esta cópia não está instalada nem marcada como portátil.", false);
    }

    private static void EnsurePayloadManifest(string directory)
    {
        string path = Path.Combine(directory, PayloadManifest.FileName);
        if (File.Exists(path)) return;

        try
        {
            string entry = Path.GetFileName(ResolveEntry(directory, Environment.ProcessPath ?? string.Empty));
            PayloadManifest manifest = PayloadManifest.Compute(directory, AppVersion.ForEntry(), entry);
            manifest.Save(path);
        }
        catch
        {
            // sem manifesto a cópia instalada volta a atualizar pelo arquivo inteiro
        }
    }

    private static string ResolveEntry(string directory, string currentExe)
    {
        string manifestPath = Path.Combine(directory, PayloadManifest.FileName);
        if (File.Exists(manifestPath))
        {
            try
            {
                string entry = PayloadManifest.Load(manifestPath).EntryExecutable;
                if (!string.IsNullOrWhiteSpace(entry))
                {
                    string path = Path.Combine(directory, entry.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(path)) return path;
                }
            }
            catch
            {
                // usa o nome do processo atual
            }
        }

        string sameName = Path.Combine(directory, Path.GetFileName(currentExe));
        if (File.Exists(sameName)) return sameName;
        string stable = Path.Combine(directory, DeploymentLayout.LauncherExecutableName);
        return File.Exists(stable) ? stable : sameName;
    }

    private static bool StartPostUpdate(string exe, int pid)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                // ShellExecute: o processo novo ganha handles próprios. Com herança,
                // quem chamou o --install (setup, bootstrap, rb) ficaria com o stdout
                // preso até o usuário fechar a janela do launcher.
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory
            };
            psi.ArgumentList.Add(LauncherUpdateService.PostUpdateArg);
            psi.ArgumentList.Add(pid.ToString());
            return Process.Start(psi) is not null;
        }
        catch
        {
            return false;
        }
    }

    private static void CopyIfMissing(string source, string destination)
    {
        if (!Directory.Exists(source) || Directory.Exists(destination)) return;
        PayloadApplier.CopyTree(source, destination);
    }

    private static void ScheduleDelete(string directory)
    {
        string script = Path.Combine(Path.GetTempPath(), "ribanense-uninstall-" + Guid.NewGuid().ToString("N") + ".cmd");
        string quoted = directory.Replace("\"", string.Empty);
        File.WriteAllText(script,
            "@echo off\r\n" +
            "timeout /t 2 /nobreak >nul\r\n" +
            $"rmdir /s /q \"{quoted}\"\r\n" +
            "del \"%~f0\"\r\n");
        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

    private static bool IsUnderDirectory(string path, string root)
    {
        string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadManifestVersion(string directory)
    {
        try
        {
            string path = Path.Combine(directory, PayloadManifest.FileName);
            return File.Exists(path) ? PayloadManifest.Load(path).Version : null;
        }
        catch
        {
            return null;
        }
    }
}
