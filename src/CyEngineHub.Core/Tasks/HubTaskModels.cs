namespace CyEngineHub.Core.Tasks;

public enum HubTaskStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Canceled,
}

public sealed record HubTaskSnapshot(
    Guid Id,
    string Category,
    string Title,
    HubTaskStatus Status,
    double? Progress,
    string? Message,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string? Error)
{
    public bool IsDownload { get; init; }
    public string? Stage { get; init; }
    public IReadOnlyList<HubTaskLink> Links { get; init; } = [];

}

public sealed record HubTaskLink(string Kind, string Id, string Label, string? Source = null);

public sealed record HubTaskDefinition(
    string Category,
    string Title,
    Func<HubTaskContext, CancellationToken, Task> ExecuteAsync)
{
    public bool IsDownload { get; init; }
    public bool IsInstallation { get; init; }
    public HubTaskResources Resources { get; init; } = new();
    public IReadOnlyList<HubTaskLink> Links { get; init; } = [];

    public HubTaskDefinition(string category, string title, IReadOnlyList<HubTaskLink> links,
        Func<HubTaskContext, CancellationToken, Task> executeAsync)
        : this(category, title, executeAsync) => Links = links.ToArray();
}

/// <summary>Declared writes and I/O destinations, independent of task titles/categories.</summary>
public sealed record HubTaskResources
{
    public IReadOnlyList<string> ExclusivePaths { get; init; } = [];
    public IReadOnlyList<string> ExclusiveKeys { get; init; } = [];
    public IReadOnlyList<string> SharedKeys { get; init; } = [];
    public IReadOnlyList<string> DiskPaths { get; init; } = [];
}

public sealed class HubTaskContext
{
    private readonly Action<double?, string?, bool, string?> _report;

    private readonly Func<Task> _beginInstallation;

    internal HubTaskContext(Action<double?, string?, bool, string?> report, Func<Task> beginInstallation)
    {
        _report = report;
        _beginInstallation = beginInstallation;
    }

    /// <summary>Release the shared download slot and wait for disk capacity without releasing the target path.</summary>
    public Task BeginInstallationAsync() => _beginInstallation();

    public void Report(double? progress = null, string? message = null)
    {
        if (progress is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(progress), "Progress must be between 0 and 1.");
        }

        _report(progress, message, false, null);
    }

    /// <summary>Starts an unquantified phase without retaining a previous phase's percentage.</summary>
    public void ReportIndeterminate(string? message = null) => _report(null, message, true, null);

    public void ReportStage(string stage, double? progress, string message)
    {
        if (progress is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(progress));
        _report(progress, message, progress is null, stage);
    }
}

public sealed class HubTaskHandle
{
    private readonly Action _cancel;

    internal HubTaskHandle(Guid id, Task<HubTaskSnapshot> completion, Action cancel)
    {
        Id = id;
        Completion = completion;
        _cancel = cancel;
    }

    public Guid Id { get; }

    public Task<HubTaskSnapshot> Completion { get; }

    public void Cancel() => _cancel();
}

public sealed class HubTaskChangedEventArgs : EventArgs
{
    public HubTaskChangedEventArgs(HubTaskSnapshot task)
    {
        Task = task;
    }

    public HubTaskSnapshot Task { get; }
}
