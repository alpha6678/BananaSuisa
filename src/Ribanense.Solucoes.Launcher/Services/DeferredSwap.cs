using System.Diagnostics;
using System.IO;
using System.Text;

namespace Ribanense.Solucoes.Launcher.Services;

/// <summary>
/// Troca a pasta do launcher depois que o processo atual encerra.
///
/// O Windows não deixa renomear um diretório que contém a imagem de um processo
/// em execução: com o diretório de trabalho atual dentro dele o erro é
/// <c>ERROR_SHARING_VIOLATION</c> e, com o diretório de trabalho fora, 
/// <c>ERROR_ACCESS_DENIED</c> (as DLLs do .NET continuam mapeadas). Por isso o
/// swap (pasta atual → <c>.old-</c>, staging → pasta atual, abrir a versão nova)
/// é delegado a um helper independente, que espera este processo sair.
/// </summary>
internal static class DeferredSwap
{
    private const string HelperLogName = "launcher-update-swap.log";

    /// <summary>
    /// Inicia o helper. <paramref name="finalDir"/> é a pasta em uso,
    /// <paramref name="stagingDir"/> já contém a versão nova pronta.
    /// </summary>
    public static ProcessStartInfo Start(
        string finalDir,
        string stagingDir,
        string entryExecutable,
        bool hadFinal,
        int currentProcessId)
    {
        string logPath = Path.Combine(Path.GetDirectoryName(finalDir) ?? finalDir, HelperLogName);
        string script = BuildScript(finalDir, stagingDir, entryExecutable, hadFinal, currentProcessId, logPath);

        return new ProcessStartInfo(PowerShellPath())
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            // Fora da pasta que sera trocada: um cwd dentro dela segura o diretorio.
            WorkingDirectory = Path.GetTempPath(),
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script))
        };
    }

    /// <summary>
    /// Windows PowerShell 5.1 por caminho absoluto: o PATH pode ter sido alterado
    /// e o app roda a partir de uma pasta temporária de atualização.
    /// </summary>
    private static string PowerShellPath()
    {
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string full = Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        return File.Exists(full) ? full : "powershell.exe";
    }

    internal static string BuildScript(
        string finalDir,
        string stagingDir,
        string entryExecutable,
        bool hadFinal,
        int currentProcessId,
        string logPath)
    {
        // Nomes gerados ao lado da pasta em uso; o proprio helper remove o .old-* no fim.
        string oldDir = finalDir + ".old-" + Guid.NewGuid().ToString("N")[..8];
        string entryPath = Path.Combine(finalDir, entryExecutable);

        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$log = {Quote(logPath)}");
        sb.AppendLine("function Note($m) { try { Add-Content -LiteralPath $log -Value ((Get-Date).ToString('O') + ' ' + $m) } catch { } }");
        sb.AppendLine($"$final = {Quote(finalDir)}");
        sb.AppendLine($"$staging = {Quote(stagingDir)}");
        sb.AppendLine($"$old = {Quote(oldDir)}");
        sb.AppendLine($"$entry = {Quote(entryPath)}");
        sb.AppendLine($"$hadFinal = ${(hadFinal ? "true" : "false")}");
        sb.AppendLine($"$targetPid = {currentProcessId}");
        sb.AppendLine();
        sb.AppendLine("Note \"helper iniciado; aguardando pid $targetPid encerrar.\"");
        sb.AppendLine("try { Wait-Process -Id $targetPid -Timeout 120 -ErrorAction Stop } catch { Note 'timeout ou processo ja saiu.' }");
        sb.AppendLine("Start-Sleep -Milliseconds 400");
        sb.AppendLine();
        // O desbloqueio nao e instantaneo: as DLLs soltam alguns ms depois do exit.
        sb.AppendLine("$swapped = $false");
        sb.AppendLine("for ($i = 1; $i -le 60; $i++) {");
        sb.AppendLine("    try {");
        sb.AppendLine("        if ($hadFinal -and (Test-Path -LiteralPath $final)) {");
        sb.AppendLine("            Move-Item -LiteralPath $final -Destination $old -ErrorAction Stop");
        sb.AppendLine("        }");
        sb.AppendLine("        Move-Item -LiteralPath $staging -Destination $final -ErrorAction Stop");
        sb.AppendLine("        $swapped = $true");
        sb.AppendLine("        Note \"swap concluido na tentativa $i.\"");
        sb.AppendLine("        break");
        sb.AppendLine("    } catch {");
        sb.AppendLine("        Note \"tentativa $i falhou: $($_.Exception.Message)\"");
        // Desfaz um move parcial, senao a proxima tentativa encontra tudo fora do lugar.
        sb.AppendLine("        if ((Test-Path -LiteralPath $old) -and -not (Test-Path -LiteralPath $final)) {");
        sb.AppendLine("            try { Move-Item -LiteralPath $old -Destination $final -ErrorAction Stop } catch { }");
        sb.AppendLine("        }");
        sb.AppendLine("        Start-Sleep -Milliseconds 300");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("if (-not $swapped) { Note 'swap desistiu apos 60 tentativas.'; exit 1 }");
        sb.AppendLine();
        sb.AppendLine("$cleanup = if ($hadFinal) { $old } else { '' }");
        sb.AppendLine("Note \"abrindo $entry\"");
        sb.AppendLine("try {");
        sb.AppendLine("    Start-Process -FilePath $entry -ArgumentList @('--post-update', \"$targetPid\") -WorkingDirectory $final -WindowStyle Normal | Out-Null");
        sb.AppendLine("    Note 'nova versao aberta.'");
        sb.AppendLine("} catch {");
        sb.AppendLine("    Note \"falha ao abrir a nova versao: $($_.Exception.Message)\"");
        // Se a versao nova nem abre, devolve a anterior: evita ficar sem launcher.
        sb.AppendLine("    if ($cleanup -and (Test-Path -LiteralPath $cleanup)) {");
        sb.AppendLine("        try {");
        sb.AppendLine("            if (Test-Path -LiteralPath $final) { Remove-Item -LiteralPath $final -Recurse -Force }");
        sb.AppendLine("            Move-Item -LiteralPath $cleanup -Destination $final -ErrorAction Stop");
        sb.AppendLine("            Note 'versao anterior restaurada por seguranca.'");
        sb.AppendLine("        } catch { Note \"falha ao restaurar: $($_.Exception.Message)\" }");
        sb.AppendLine("    }");
        sb.AppendLine("    exit 1");
        sb.AppendLine("}");
        sb.AppendLine();
        // A pasta antiga e removida aqui: o caminho nao passa por linha de comando
        // (onde acentos se perdem entre processos) e a nova versao ja esta no ar.
        sb.AppendLine("if ($cleanup) {");
        sb.AppendLine("    Start-Sleep -Milliseconds 800");
        sb.AppendLine("    for ($k = 1; $k -le 40; $k++) {");
        sb.AppendLine("        try { if (Test-Path -LiteralPath $cleanup) { Remove-Item -LiteralPath $cleanup -Recurse -Force -ErrorAction Stop }; Note 'pasta antiga removida.'; break }");
        sb.AppendLine("        catch { Start-Sleep -Milliseconds 500 }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>Literal PowerShell entre aspas simples (a aspa simples dobra).</summary>
    private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
}
