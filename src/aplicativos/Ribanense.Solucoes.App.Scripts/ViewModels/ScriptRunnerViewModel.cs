using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Ribanense.Solucoes.App.Scripts.Scripts.Catalog;
using Ribanense.Solucoes.App.Scripts.Scripts.Commands;
using Ribanense.Solucoes.PluginSDK.Logging;
using Ribanense.Solucoes.UI;
using Ribanense.Solucoes.UI.Mvvm;

namespace Ribanense.Solucoes.App.Scripts.ViewModels;

/// <summary>
/// Tela comum de um script do catálogo: ações, confirmação, log ao vivo
/// e comando copiável.
/// </summary>
public sealed class ScriptRunnerViewModel : ObservableObject
{
    private readonly CatalogScript _script;
    private readonly ICommandSequenceRunner _runner;
    private readonly IAppJsonLog? _logger;
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private string? _statusText;
    private string _commandPreview = string.Empty;

    public ScriptRunnerViewModel(
        CatalogScript script,
        ICommandSequenceRunner runner,
        IAppJsonLog? logger = null)
    {
        _script = script ?? throw new ArgumentNullException(nameof(script));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _logger = logger;

        Actions = new ObservableCollection<ScriptActionViewModel>(
            script.Actions.Select(a => new ScriptActionViewModel(a)));
        LogLines = new ObservableCollection<string>();
        StatusText = "Escolha uma ação.";
        CommandPreview = BuildPreview(script.Actions[0]);

        RunActionCommand = new AsyncRelayCommand(
            p => RunActionAsync(p as ScriptActionViewModel),
            _ => !IsBusy);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy);
        CopyCommandCommand = new RelayCommand(CopyCommand, () => !string.IsNullOrWhiteSpace(CommandPreview));
        CopyLogCommand = new RelayCommand(
            () => LogLinesClipboard.CopyOrWarn(LogLines, "Scripts"),
            () => LogLines.Count > 0);
        CancelRestartCommand = new RelayCommand(CancelRestart, () => ShowRestartHint);
    }

    public string Title => _script.Name;
    public string Details => _script.Details;
    public string Category => _script.Category;
    public bool RequiresElevation => _script.RequiresElevation;
    public bool RequiresRestart => _script.RequiresRestart;
    public bool ShowRestartHint { get; private set; }

    public string ElevationHint => RequiresElevation
        ? "Algumas ações pedem administrador. Confirme o aviso do Windows (UAC) quando aparecer."
        : "Nenhuma ação deste grupo pede administrador.";

    public ObservableCollection<ScriptActionViewModel> Actions { get; }
    public ObservableCollection<string> LogLines { get; }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string? StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string CommandPreview
    {
        get => _commandPreview;
        private set => SetProperty(ref _commandPreview, value);
    }

    public ICommand RunActionCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand CopyCommandCommand { get; }
    public ICommand CopyLogCommand { get; }
    public ICommand CancelRestartCommand { get; }

    private async Task RunActionAsync(ScriptActionViewModel? item)
    {
        if (item is null || IsBusy) return;

        var action = item.Action;
        CommandPreview = BuildPreview(action);

        if (action.RequiresConfirmation)
        {
            string message = action.ConfirmationMessage ?? $"Executar \"{action.Label}\"?";
            var answer = MessageBox.Show(
                message,
                "Scripts",
                MessageBoxButton.YesNo,
                action.IsDestructive ? MessageBoxImage.Warning : MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                StatusText = "Ação cancelada.";
                return;
            }
        }

        IsBusy = true;
        ShowRestartHint = false;
        OnPropertyChanged(nameof(ShowRestartHint));
        LogLines.Clear();
        StatusText = $"Executando: {action.Label}";
        Log($"Iniciando {action.Label}...");

        _cts = new CancellationTokenSource();
        try
        {
            var steps = action.BuildSteps();
            var progress = new Progress<string>(Log);
            var results = await _runner
                .RunSequenceAsync(steps, progress, _cts.Token, stopOnError: true)
                .ConfigureAwait(true);

            bool ok = results.Count > 0 && results.All(r => r.Succeeded);
            if (ok)
            {
                StatusText = action.RequiresRestart
                    ? $"{action.Label}: concluído. Reinicie o computador se a ação pedir."
                    : $"{action.Label}: concluído.";
                if (action.RequiresRestart)
                {
                    ShowRestartHint = true;
                    OnPropertyChanged(nameof(ShowRestartHint));
                    Log("Se um reinício foi agendado, cancele com: shutdown /a");
                }
            }
            else
            {
                var failed = results.LastOrDefault(r => !r.Succeeded);
                StatusText = failed?.Error is { } err
                    ? $"{action.Label}: {err}"
                    : $"{action.Label}: terminou com erro. Veja o log.";
            }

            Log(StatusText ?? string.Empty);
        }
        catch (OperationCanceledException)
        {
            StatusText = "Execução cancelada.";
            Log(StatusText);
        }
        catch (Exception ex)
        {
            StatusText = $"Erro: {ex.Message}";
            Log(StatusText);
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void CopyCommand()
    {
        if (string.IsNullOrWhiteSpace(CommandPreview)) return;
        LogLinesClipboard.CopyOrWarn(CommandPreview.Split(Environment.NewLine), "Scripts");
    }

    private void CancelRestart()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown.exe", "/a")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Log("Pedido de cancelamento de reinício enviado (shutdown /a).");
            StatusText = "Tentativa de cancelar o reinício enviada.";
        }
        catch (Exception ex)
        {
            StatusText = $"Não foi possível cancelar o reinício: {ex.Message}";
            Log(StatusText);
        }
    }

    private static string BuildPreview(ScriptAction action)
    {
        try
        {
            return string.Join(Environment.NewLine, action.BuildSteps().Select(s => s.ToCommandText()));
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private void Log(string line)
    {
        if (string.IsNullOrEmpty(line)) return;

        try { _logger?.Write(AppLogLevel.Information, _script.Id, line); } catch { }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            LogLines.Add(line);
        }
        else
        {
            dispatcher.BeginInvoke(() => LogLines.Add(line));
        }
    }
}
