using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Commands;

/// <summary>
/// Implementação padrão de <see cref="ICommandSequenceRunner"/>. Comandos sem
/// elevação têm stdout/stderr capturados e transmitidos linha a linha (modo
/// "terminal" embutido). Comandos elevados gravam a saída em um arquivo
/// temporário, porque o Windows não redireciona stdout de um processo
/// iniciado com UAC a partir de um processo não elevado.
/// </summary>
public sealed class CommandSequenceRunner : ICommandSequenceRunner
{
    private const int UacCancelledExitCode = 1223;

    public async Task<IReadOnlyList<CommandStepResult>> RunSequenceAsync(
        IReadOnlyList<ShellCommandStep> steps,
        IProgress<string>? onLine,
        CancellationToken ct,
        bool stopOnError = true)
    {
        if (steps is null) throw new ArgumentNullException(nameof(steps));

        var results = new List<CommandStepResult>();

        foreach (var step in steps)
        {
            ct.ThrowIfCancellationRequested();

            onLine?.Report($"› {step.Description}");
            onLine?.Report($"  comando: {step.ToCommandText()}");

            var result = await RunStepAsync(step, onLine, ct).ConfigureAwait(false);
            results.Add(result);

            if (!result.Started)
            {
                onLine?.Report($"  falha ao iniciar: {result.Error}");
                if (stopOnError) break;
                continue;
            }

            onLine?.Report(result.ExitCode == 0
                ? "  concluído (código 0)."
                : $"  concluído com código {result.ExitCode}.");

            if (stopOnError && result.ExitCode != 0) break;
        }

        return results;
    }

    private static async Task<CommandStepResult> RunStepAsync(ShellCommandStep step, IProgress<string>? onLine, CancellationToken ct)
    {
        if (step.RequiresElevation)
        {
            return await RunElevatedAsync(step, onLine, ct).ConfigureAwait(false);
        }

        bool showWindow = step.ShowWindow;
        var psi = new ProcessStartInfo(step.Executable)
        {
            UseShellExecute = showWindow,
            CreateNoWindow = !showWindow,
            RedirectStandardOutput = !showWindow,
            RedirectStandardError = !showWindow,
            WindowStyle = showWindow ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden,
        };

        foreach (var arg in step.Arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };

        try
        {
            if (!process.Start())
            {
                return new CommandStepResult(step, false, null, "o processo não iniciou.");
            }
        }
        catch (Exception ex)
        {
            return new CommandStepResult(step, false, null, ex.Message);
        }

        if (!showWindow)
        {
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) onLine?.Report("  " + e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) onLine?.Report("  " + e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        return new CommandStepResult(step, true, process.ExitCode, null);
    }

    private static async Task<CommandStepResult> RunElevatedAsync(
        ShellCommandStep step,
        IProgress<string>? onLine,
        CancellationToken ct)
    {
        string id = Guid.NewGuid().ToString("N")[..12];
        string logPath = Path.Combine(Path.GetTempPath(), "ribanense-scripts-" + id + ".log");
        string wrapperPath = Path.Combine(Path.GetTempPath(), "ribanense-scripts-" + id + ".ps1");

        await File.WriteAllTextAsync(logPath, string.Empty, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(wrapperPath, BuildElevatedWrapper(step, logPath), ct).ConfigureAwait(false);

        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(wrapperPath);

        Process? process = null;
        try
        {
            process = Process.Start(psi);
            if (process is null)
            {
                return new CommandStepResult(step, false, null, "o processo não iniciou.");
            }
        }
        catch (Win32Exception win32) when (win32.NativeErrorCode == UacCancelledExitCode)
        {
            TryDelete(wrapperPath);
            TryDelete(logPath);
            return new CommandStepResult(step, false, null, "elevação cancelada pelo usuário (UAC).");
        }
        catch (Exception ex)
        {
            TryDelete(wrapperPath);
            TryDelete(logPath);
            return new CommandStepResult(step, false, null, ex.Message);
        }

        using (process)
        {
            var reported = 0;
            try
            {
                while (!process.HasExited)
                {
                    ct.ThrowIfCancellationRequested();
                    reported = FlushLog(logPath, reported, onLine);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                }

                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                FlushLog(logPath, reported, onLine);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw;
            }
            finally
            {
                TryDelete(wrapperPath);
                TryDelete(logPath);
            }

            return new CommandStepResult(step, true, process.ExitCode, null);
        }
    }

    internal static string BuildElevatedWrapper(ShellCommandStep step, string logPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$log = '" + EscapePs(logPath) + "'");
        sb.AppendLine("$exe = '" + EscapePs(step.Executable) + "'");
        sb.Append("$argList = @(");
        for (int i = 0; i < step.Arguments.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append("'").Append(EscapePs(step.Arguments[i])).Append("'");
        }
        sb.AppendLine(")");
        sb.AppendLine("& $exe @argList *>&1 | ForEach-Object {");
        sb.AppendLine("    $line = \"$_\"");
        sb.AppendLine("    Add-Content -LiteralPath $log -Value $line -Encoding UTF8");
        sb.AppendLine("}");
        sb.AppendLine("$code = $LASTEXITCODE");
        sb.AppendLine("if ($null -eq $code) { $code = 0 }");
        sb.AppendLine("exit $code");
        return sb.ToString();
    }

    private static int FlushLog(string logPath, int alreadyReported, IProgress<string>? onLine)
    {
        try
        {
            if (!File.Exists(logPath)) return alreadyReported;

            using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            int index = 0;
            while (reader.ReadLine() is { } line)
            {
                if (index >= alreadyReported)
                {
                    onLine?.Report("  " + line);
                }
                index++;
            }
            return index;
        }
        catch (IOException)
        {
            return alreadyReported;
        }
    }

    private static string EscapePs(string value) => value.Replace("'", "''");

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
    }
}
