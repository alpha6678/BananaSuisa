using Ribanense.Solucoes.App.Scripts.Scripts.Commands;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

/// <summary>
/// Uma ação executável de um script do catálogo (diagnóstico, correção leve
/// ou correção pesada).
/// </summary>
public sealed class ScriptAction
{
    public ScriptAction(
        string id,
        string label,
        string description,
        Func<IReadOnlyList<ShellCommandStep>> buildSteps,
        bool requiresConfirmation = false,
        string? confirmationMessage = null,
        bool requiresRestart = false,
        bool isDestructive = false,
        bool requiresElevation = false)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Label = label ?? throw new ArgumentNullException(nameof(label));
        Description = description ?? throw new ArgumentNullException(nameof(description));
        BuildSteps = buildSteps ?? throw new ArgumentNullException(nameof(buildSteps));
        RequiresConfirmation = requiresConfirmation;
        ConfirmationMessage = confirmationMessage;
        RequiresRestart = requiresRestart;
        IsDestructive = isDestructive;
        RequiresElevation = requiresElevation;
    }

    public string Id { get; }
    public string Label { get; }
    public string Description { get; }
    public Func<IReadOnlyList<ShellCommandStep>> BuildSteps { get; }
    public bool RequiresConfirmation { get; }
    public string? ConfirmationMessage { get; }
    public bool RequiresRestart { get; }
    public bool IsDestructive { get; }
    public bool RequiresElevation { get; }
}
