using System.Text;
using Ribanense.Solucoes.App.Scripts.Scripts.Commands;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

/// <summary>
/// Monta um passo PowerShell a partir do texto do script. Usa
/// <c>-EncodedCommand</c> para evitar limite de tamanho e problemas de aspas.
/// </summary>
public static class PowerShellCommand
{
    public static ShellCommandStep Create(
        string description,
        string script,
        bool requiresElevation,
        bool showWindow = false)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Descrição obrigatória.", nameof(description));
        if (string.IsNullOrWhiteSpace(script))
            throw new ArgumentException("Script obrigatório.", nameof(script));

        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        return new ShellCommandStep(
            Description: description,
            Executable: "powershell.exe",
            Arguments: new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-EncodedCommand", encoded },
            RequiresElevation: requiresElevation,
            ShowWindow: showWindow);
    }

    public static string Decode(ShellCommandStep step)
    {
        if (step is null) throw new ArgumentNullException(nameof(step));
        int index = -1;
        for (int i = 0; i < step.Arguments.Count; i++)
        {
            if (string.Equals(step.Arguments[i], "-EncodedCommand", StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || index + 1 >= step.Arguments.Count)
            throw new InvalidOperationException("O passo não contém -EncodedCommand.");

        byte[] bytes = Convert.FromBase64String(step.Arguments[index + 1]);
        return Encoding.Unicode.GetString(bytes);
    }
}
