using Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

namespace Ribanense.Solucoes.App.Scripts.ViewModels;

public sealed class ScriptActionViewModel
{
    public ScriptActionViewModel(ScriptAction action)
    {
        Action = action ?? throw new ArgumentNullException(nameof(action));
    }

    public ScriptAction Action { get; }
    public string Label => Action.Label;
    public string Description => Action.Description;
    public bool IsDestructive => Action.IsDestructive;
    public bool RequiresElevation => Action.RequiresElevation;
    public string ElevationHint => RequiresElevation
        ? "Pede administrador."
        : "Não pede administrador.";
}
