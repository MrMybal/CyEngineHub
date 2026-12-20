using System.Windows.Input;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private ICommand? _showActionsCommand;
    private int _engineDetailsTab;
    public int EngineDetailsTab { get => _engineDetailsTab; set => SetProperty(ref _engineDetailsTab, Math.Clamp(value, 0, 2)); }
    public ICommand ShowActionsCommand => _showActionsCommand ??= new RelayCommand(() => ShowSection(PageSection.Actions));
    public bool IsActionsVisible => _section == PageSection.Actions;
    public bool IsActionsNavigationActive => IsActionsVisible;
    public IEnumerable<TaskItemViewModel> VisibleActivityTasks => Tasks.Where(task => task.IsDownload != IsActionsVisible)
        .OrderBy(task => task.IsRunning ? 0 : task.IsQueued ? 1 : task.IsFailed && !task.IsSuperseded ? 2 : 3)
        .ThenBy(task => task.CanCancel ? task.CreatedAt.UtcTicks : -task.CreatedAt.UtcTicks);
    public int RunningDownloads => Tasks.Count(task => task.IsDownload && task.IsRunning);
    public int QueuedDownloads => Tasks.Count(task => task.IsDownload && task.IsQueued);
    public int RunningActions => Tasks.Count(task => !task.IsDownload && task.IsRunning);
    public int QueuedActions => Tasks.Count(task => !task.IsDownload && task.IsQueued);
    public int FailedActions => Tasks.Count(task => !task.IsDownload && task.IsFailed && !task.IsSuperseded);
    public int FailedDownloads => Tasks.Count(task => task.IsDownload && task.IsFailed && !task.IsSuperseded);
    private void NotifyActivityQueues()
    {
        foreach (var property in new[] { nameof(VisibleActivityTasks), nameof(RunningDownloads), nameof(QueuedDownloads), nameof(RunningActions), nameof(QueuedActions), nameof(FailedDownloads), nameof(FailedActions) })
            OnPropertyChanged(property);
    }
}
