using Ribanense.Solucoes.App.Scripts.Scripts;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

/// <summary>
/// Script do catálogo com uma ou mais ações e avisos de admin/reinício.
/// </summary>
public sealed class CatalogScript : IScript
{
    public CatalogScript(
        string id,
        string name,
        string description,
        string category,
        string details,
        IReadOnlyList<ScriptAction> actions,
        bool requiresElevation = false,
        bool requiresRestart = false)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Description = description ?? throw new ArgumentNullException(nameof(description));
        Category = category ?? throw new ArgumentNullException(nameof(category));
        Details = details ?? throw new ArgumentNullException(nameof(details));
        Actions = actions ?? throw new ArgumentNullException(nameof(actions));
        if (Actions.Count == 0)
            throw new ArgumentException("O script precisa de ao menos uma ação.", nameof(actions));
        RequiresElevation = requiresElevation;
        RequiresRestart = requiresRestart;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string Category { get; }
    public string Details { get; }
    public IReadOnlyList<ScriptAction> Actions { get; }
    public bool RequiresElevation { get; }
    public bool RequiresRestart { get; }
}
