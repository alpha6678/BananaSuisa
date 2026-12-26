using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Ribanense.Solucoes.UI.Mvvm;

namespace Ribanense.Solucoes.App.Scripts.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private ScriptListItemViewModel? _selectedScript;

    public MainWindowViewModel(IEnumerable<ScriptListItemViewModel> scripts)
    {
        if (scripts is null) throw new ArgumentNullException(nameof(scripts));
        Scripts = new ObservableCollection<ScriptListItemViewModel>(scripts);
        ScriptsView = CollectionViewSource.GetDefaultView(Scripts);
        ScriptsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ScriptListItemViewModel.Category)));
        SelectedScript = Scripts.FirstOrDefault();
    }

    public ObservableCollection<ScriptListItemViewModel> Scripts { get; }

    public ICollectionView ScriptsView { get; }

    public ScriptListItemViewModel? SelectedScript
    {
        get => _selectedScript;
        set => SetProperty(ref _selectedScript, value);
    }

    public string ProductName => "Scripts";
}
