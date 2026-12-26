using System.Diagnostics;
using Ribanense.Solucoes.Launcher.Services;
using Ribanense.Solucoes.Launcher.Tests.Helpers;
using Xunit;

namespace Ribanense.Solucoes.Launcher.Tests;

/// <summary>
/// O swap da pasta do launcher nao pode acontecer com o processo rodando: o
/// Windows recusa renomear um diretorio com DLLs mapeadas. Estes testes exercitam
/// o helper que faz a troca depois que o processo encerra.
/// </summary>
public class DeferredSwapTests
{
    private const string EntryName = "Ribanense.Solucoes.Launcher.exe";

    [Fact]
    public async Task Helper_swaps_folders_after_target_process_is_gone()
    {
        using var tmp = new TempFolder();
        string final = tmp.Sub("launcher");
        string staging = tmp.Sub("launcher.new-abc");

        File.WriteAllText(Path.Combine(final, "antigo.txt"), "velho");
        File.WriteAllText(Path.Combine(staging, "novo.txt"), "novo");
        InstallFakeEntry(staging);

        int deadPid = StartAndKillProcess();

        using Process helper = StartHelper(final, staging, hadFinal: true, deadPid);
        Assert.True(helper.WaitForExit(60_000), "helper nao terminou a tempo.");

        // A versao nova entra no lugar e a antiga (com o arquivo velho) sai.
        Assert.True(File.Exists(Path.Combine(final, "novo.txt")), "a versao nova nao entrou no lugar.");
        Assert.False(File.Exists(Path.Combine(final, "antigo.txt")), "arquivo da versao antiga continuou na pasta.");
        Assert.False(Directory.Exists(staging), "a pasta de staging deveria ter sido movida.");
        Assert.Empty(Directory.GetDirectories(tmp.Path, "launcher.old-*"));
    }

    [Fact]
    public async Task Helper_installs_into_empty_target_when_nothing_was_there()
    {
        using var tmp = new TempFolder();
        string final = Path.Combine(tmp.Path, "launcher"); // nao existe ainda
        string staging = tmp.Sub("launcher.new-def");
        File.WriteAllText(Path.Combine(staging, "novo.txt"), "novo");
        InstallFakeEntry(staging);

        int deadPid = StartAndKillProcess();

        using Process helper = StartHelper(final, staging, hadFinal: false, deadPid);
        Assert.True(helper.WaitForExit(60_000), "helper nao terminou a tempo.");

        Assert.True(File.Exists(Path.Combine(final, "novo.txt")));
        Assert.Empty(Directory.GetDirectories(tmp.Path, "launcher.old-*"));
    }

    [Fact]
    public async Task Helper_restores_previous_version_when_new_executable_does_not_start()
    {
        using var tmp = new TempFolder();
        string final = tmp.Sub("launcher");
        string staging = tmp.Sub("launcher.new-ghi");

        File.WriteAllText(Path.Combine(final, "antigo.txt"), "velho");
        File.WriteAllText(Path.Combine(staging, "novo.txt"), "novo");
        // Executavel invalido: Start-Process falha e o helper tem que desfazer.
        File.WriteAllText(Path.Combine(staging, EntryName), "isto nao e um exe");

        int deadPid = StartAndKillProcess();

        using Process helper = StartHelper(final, staging, hadFinal: true, deadPid);
        Assert.True(helper.WaitForExit(60_000), "helper nao terminou a tempo.");

        Assert.True(File.Exists(Path.Combine(final, "antigo.txt")), "a versao anterior deveria voltar.");
        Assert.False(File.Exists(Path.Combine(final, "novo.txt")));
    }

    [Fact]
    public void Script_quotes_paths_with_accents_and_apostrophes()
    {
        // "Usuário" e "Soluções" sao o caminho real do produto; aspa simples pode
        // aparecer em pasta escolhida pelo usuario e precisa ser duplicada.
        string script = DeferredSwap.BuildScript(
            @"C:\Users\Usuário\AppData\Local\Ribanense Soluções\runtime\0.1.21",
            @"C:\Users\Usuário\AppData\Local\Ribanense Soluções\runtime\0.1.21.new-1",
            EntryName,
            hadFinal: true,
            currentProcessId: 4242,
            logPath: @"C:\tmp\o'brien\swap.log");

        Assert.Contains("Usuário", script);
        Assert.Contains("Soluções", script);
        Assert.Contains("o''brien", script);                    // aspa simples dobrada
        Assert.Contains("$targetPid = 4242", script);           // pid passado ao helper
        Assert.Contains("Wait-Process -Id $targetPid", script); // espera o processo certo
        Assert.Contains("Move-Item", script);
        Assert.Contains("--post-update", script);
    }

    private static Process StartHelper(string final, string staging, bool hadFinal, int deadPid) =>
        Process.Start(DeferredSwap.Start(final, staging, EntryName, hadFinal, deadPid))!;

    /// <summary>
    /// Copia um executavel real para o staging: o helper precisa conseguir abrir
    /// a versao nova, senao ele desfaz o swap de proposito.
    /// </summary>
    private static void InstallFakeEntry(string stagingDir)
    {
        string whoami = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System), "whoami.exe");
        if (File.Exists(whoami))
        {
            File.Copy(whoami, Path.Combine(stagingDir, EntryName), overwrite: true);
        }
    }

    private static int StartAndKillProcess()
    {
        using Process p = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true
        })!;
        int pid = p.Id;
        try { p.Kill(entireProcessTree: true); } catch { }
        p.WaitForExit(5_000);
        return pid;
    }
}
