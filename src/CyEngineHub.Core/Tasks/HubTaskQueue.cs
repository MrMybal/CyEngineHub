namespace CyEngineHub.Core.Tasks;

public sealed class HubTaskScheduler : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly List<WorkItem> _pending = [];
    private readonly HashSet<WorkItem> _running = [];
    // A transfer keeps its path reservation and original cancellation handle across the handoff.
    private readonly List<WorkItem> _awaitingInstallation = [];
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly Dictionary<Guid, WorkItem> _active = [];
    private readonly Dictionary<Guid, HubTaskSnapshot> _finished = [];
    private readonly Task _dispatcher;
    private readonly int _maximumConcurrency;
    private readonly IHubTaskDiskResolver _disks;
    private int _downloadLimit = 3;
    private bool _disposed;

    public HubTaskScheduler(int maximumConcurrency = 1, IHubTaskDiskResolver? disks = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumConcurrency, 1);
        _maximumConcurrency = maximumConcurrency;
        _disks = disks ?? new HubTaskDiskResolver();
        _dispatcher = Task.Run(DispatchAsync);
    }

    public event EventHandler<HubTaskChangedEventArgs>? TaskChanged;

    public IReadOnlyList<HubTaskSnapshot> GetSnapshot()
    {
        lock (_gate)
        {
            return _active.Values.Select(item => item.ReadSnapshot()).Concat(_finished.Values)
                .OrderByDescending(item => item.CreatedAt).ToArray();
        }
    }

    public HubTaskSnapshot GetSnapshot(Guid id)
    {
        lock (_gate) return _active.TryGetValue(id, out var item) ? item.ReadSnapshot() : _finished[id];
    }

    public HubTaskHandle Enqueue(HubTaskDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        WorkItem item;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            item = new WorkItem(definition, RaiseChanged, _disks);
            _active[item.Id] = item;
            _pending.Add(item);
            // Publish the queued snapshot before dispatch can start this work.
            RaiseChanged(item.ReadSnapshot());
            Signal();
        }
        var id = item.Id;
        return new HubTaskHandle(id, item.Completion, () => Cancel(id));
    }

    public bool Cancel(Guid id)
    {
        WorkItem? item;
        lock (_gate)
        {
            if (!_active.TryGetValue(id, out item)) return _finished.ContainsKey(id);
        }
        item.Cancel();
        return true;
    }

    public void SetDownloadConcurrency(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 16);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _downloadLimit = count;
            Signal();
        }
    }

    private void Signal()
    {
        try { _wake.Release(); }
        catch (SemaphoreFullException) { }
    }

    private void RaiseChanged(HubTaskSnapshot snapshot)
    {
        if (snapshot.FinishedAt.HasValue)
        {
            lock (_gate)
            {
                _finished[snapshot.Id] = snapshot;
                _active.Remove(snapshot.Id);
                Signal();
            }
        }
        TaskChanged?.Invoke(this, new HubTaskChangedEventArgs(snapshot));
    }

    private async Task DispatchAsync()
    {
        while (true)
        {
            await _wake.WaitAsync().ConfigureAwait(false);
            List<WorkItem> ready = [];
            lock (_gate)
            {
                _pending.RemoveAll(item => item.ReadSnapshot().Status != HubTaskStatus.Queued);
                if (_disposed)
                {
                    if (_active.Count == 0 && _running.Count == 0)
                    {
                        _wake.Dispose();
                        return;
                    }
                    continue;
                }
                foreach (var item in _awaitingInstallation.ToArray())
                {
                    if (item.ReadSnapshot().Status != HubTaskStatus.Queued) continue;
                    var reason = CapacityWaitReason(item);
                    if (reason is not null) { item.Waiting("Téléchargement terminé. " + reason); continue; }
                    _awaitingInstallation.Remove(item);
                    item.StartInstallation();
                }
                List<WorkItem> earlierWaiting = [];
                foreach (var item in _pending.ToArray())
                {
                    var earlierWriter = earlierWaiting.FirstOrDefault(earlier =>
                        item.Keys.Intersect(earlier.Keys.Concat(earlier.SharedKeys), StringComparer.OrdinalIgnoreCase).Any() ||
                        item.SharedKeys.Intersect(earlier.Keys, StringComparer.OrdinalIgnoreCase).Any() ||
                        item.Paths.Any(path => earlier.Paths.Any(other => Overlap(path, other))));
                    var reason = earlierWriter is null ? WaitingReason(item) : $"En attente : priorité à « {earlierWriter.Title} » sur le même projet/pack.";
                    if (reason is not null) { item.Waiting(reason); earlierWaiting.Add(item); continue; }
                    _pending.Remove(item);
                    _running.Add(item);
                    ready.Add(item);
                }
            }
            // A blocked earlier item does not occupy a worker or block independent work.
            foreach (var item in ready) _ = Task.Run(() => ExecuteAsync(item));
        }
    }

    private string? WaitingReason(WorkItem item)
    {
        foreach (var active in _running)
        {
            if (item.Paths.Any(path => active.Paths.Any(other => Overlap(path, other))))
                return $"En attente : le même projet/dossier est utilisé par « {active.Title} ».";
            if (item.Keys.Intersect(active.Keys.Concat(active.SharedKeys), StringComparer.OrdinalIgnoreCase).Any() ||
                item.SharedKeys.Intersect(active.Keys, StringComparer.OrdinalIgnoreCase).Any())
                return $"En attente : le même pack/ressource est utilisé par « {active.Title} ».";
        }
        return CapacityWaitReason(item);
    }

    private string? CapacityWaitReason(WorkItem item)
    {
        if (item.IsDownload)
            return _running.Count(active => active.IsDownload) >= _downloadLimit
                ? $"En attente : limite de {_downloadLimit} téléchargements simultanés." : null;

        // Local installation and reconstruction have their own budget. A queued
        // handoff owns its path but consumes neither a transfer nor a disk slot.
        foreach (var disk in item.Disks)
        {
            var users = _running.Where(active => !active.IsDownload && !active.WaitingForInstallation && active.Disks.Any(other => other.Id.Equals(disk.Id, StringComparison.OrdinalIgnoreCase))).ToArray();
            var limit = users.SelectMany(active => active.Disks).Where(other => other.Id.Equals(disk.Id, StringComparison.OrdinalIgnoreCase))
                .Select(other => other.MaximumConcurrency).Append(disk.MaximumConcurrency).Min();
            if (users.Length >= limit)
                return $"En attente : limite d’E/S sur {disk.Label} ({limit} opération(s) simultanée(s)).";
        }
        var limitForLane = item.IsInstallation ? 4 : _maximumConcurrency;
        if (_running.Count(active => !active.IsDownload && !active.WaitingForInstallation &&
                active.IsInstallation == item.IsInstallation) >= limitForLane)
            return item.IsInstallation ? "En attente : limite de 4 installations simultanées." : "En attente : une autre action est en cours.";
        return null;
    }

    private Task BeginInstallationAsync(WorkItem item, CancellationToken token)
    {
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (!item.IsDownload) throw new InvalidOperationException("Cette opération n’est pas en téléchargement.");
            var ready = item.QueueInstallation();
            _awaitingInstallation.Add(item);
            Signal();
            return ready.WaitAsync(token);
        }
    }

    private static bool Overlap(string first, string second) =>
        first.Equals(second, StringComparison.OrdinalIgnoreCase) ||
        first.StartsWith(Path.TrimEndingDirectorySeparator(second) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
        second.StartsWith(Path.TrimEndingDirectorySeparator(first) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private async Task ExecuteAsync(WorkItem item)
    {
        try { await item.ExecuteAsync(BeginInstallationAsync).ConfigureAwait(false); }
        finally { lock (_gate) { _awaitingInstallation.Remove(item); _running.Remove(item); Signal(); } }
    }

    public ValueTask DisposeAsync()
    {
        WorkItem[] active;
        lock (_gate)
        {
            if (_disposed) return new ValueTask(_dispatcher);
            _disposed = true;
            active = _active.Values.ToArray();
            Signal();
        }
        foreach (var item in active) item.Cancel();
        return new ValueTask(_dispatcher);
    }

    private sealed class WorkItem
    {
        private readonly object _gate = new();
        private readonly HubTaskDefinition _definition;
        private CancellationTokenSource? _cancellation;
        private Task? _cancelCallbacks;
        private readonly TaskCompletionSource<HubTaskSnapshot> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Action<HubTaskSnapshot> _changed;
        private HubTaskSnapshot _snapshot;

        public WorkItem(HubTaskDefinition definition, Action<HubTaskSnapshot> changed,
            IHubTaskDiskResolver disks)
        {
            if (definition.IsDownload && definition.IsInstallation) throw new ArgumentException("A task must use one lane.", nameof(definition));
            _definition = definition;
            _changed = changed;
            Paths = definition.Resources.ExclusivePaths.Concat(definition.Links.Where(link => link.Kind is "project" or "engine")
                    .Select(link => Path.GetExtension(link.Id).Equals(".uproject", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetDirectoryName(link.Id)! : link.Id))
                .Select(Path.GetFullPath).Select(Path.TrimEndingDirectorySeparator)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Keys = definition.Resources.ExclusiveKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            SharedKeys = definition.Resources.SharedKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Disks = definition.Resources.DiskPaths.Concat(Paths).SelectMany(disks.Resolve).GroupBy(disk => disk.Id, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.MinBy(disk => disk.MaximumConcurrency)!).ToArray();
            Id = Guid.NewGuid();
            _snapshot = new(Id, definition.Category, definition.Title, HubTaskStatus.Queued, null, null,
                DateTimeOffset.UtcNow, null, null, null) { Links = definition.Links.ToArray(), IsDownload = definition.IsDownload };
        }

        public Guid Id { get; }
        public string Title => _definition.Title;
        private TaskCompletionSource? _installationReady;
        public bool IsDownload => _definition.IsDownload && _installationReady is null;
        public bool IsInstallation => _definition.IsInstallation || _installationReady is not null;
        public bool WaitingForInstallation => _installationReady is { Task.IsCompleted: false };

        public Task QueueInstallation()
        {
            _installationReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Update(current => current with
            {
                IsDownload = false, Status = HubTaskStatus.Queued, Stage = null, Progress = null,
                Message = "Téléchargement terminé. En attente d’installation."
            });
            return _installationReady.Task;
        }

        public void StartInstallation()
        {
            Update(current => current with
            {
                Status = HubTaskStatus.Running, Stage = "Préparation", Message = "Téléchargement terminé. Préparation des fichiers…"
            });
            _installationReady!.TrySetResult();
        }
        public string[] Paths { get; }
        public string[] Keys { get; }
        public string[] SharedKeys { get; }
        public HubTaskDisk[] Disks { get; }
        public Task<HubTaskSnapshot> Completion => _completion.Task;
        public HubTaskSnapshot ReadSnapshot() { lock (_gate) { return _snapshot; } }

        public void Waiting(string reason)
        {
            HubTaskSnapshot snapshot;
            lock (_gate)
            {
                if (_snapshot.Status != HubTaskStatus.Queued || _snapshot.Message == reason) return;
                snapshot = _snapshot = _snapshot with { Message = reason };
            }
            _changed(snapshot);
        }

        public void Cancel()
        {
            HubTaskSnapshot snapshot;
            lock (_gate)
            {
                if (_cancellation is not null && !_snapshot.FinishedAt.HasValue)
                {
                    _cancelCallbacks ??= _cancellation.CancelAsync();
                    return;
                }
                if (_snapshot.Status != HubTaskStatus.Queued) return;
                snapshot = _snapshot = _snapshot with { Status = HubTaskStatus.Canceled, FinishedAt = DateTimeOffset.UtcNow, Message = "Annulé avant le démarrage." };
            }
            _changed(snapshot);
            _completion.TrySetResult(snapshot);
        }

        public async Task ExecuteAsync(Func<WorkItem, CancellationToken, Task> beginInstallation)
        {
            HubTaskSnapshot started;
            using var cancellation = new CancellationTokenSource();
            lock (_gate)
            {
                if (_snapshot.Status != HubTaskStatus.Queued) return;
                _cancellation = cancellation;
                started = _snapshot = _snapshot with { Status = HubTaskStatus.Running, StartedAt = DateTimeOffset.UtcNow, Message = null };
            }
            _changed(started);
            var context = new HubTaskContext((progress, message, indeterminate, stage) => Update(snapshot => snapshot with
            { Progress = indeterminate ? null : progress ?? snapshot.Progress, Message = message ?? snapshot.Message, Stage = stage }),
                () => beginInstallation(this, cancellation.Token));
            try
            {
                cancellation.Token.ThrowIfCancellationRequested();
                await _definition.ExecuteAsync(context, cancellation.Token).ConfigureAwait(false);
                Complete(HubTaskStatus.Completed, null);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { Complete(HubTaskStatus.Canceled, null); }
            catch (Exception exception) { Complete(HubTaskStatus.Failed, exception.Message); }
            finally
            {
                Task? callbacks;
                lock (_gate) { callbacks = _cancelCallbacks; }
                if (callbacks is not null) await callbacks.ConfigureAwait(false);
            }
        }

        private void Complete(HubTaskStatus status, string? error)
        {
            var snapshot = Update(current => current with
            { Status = status, Progress = status == HubTaskStatus.Completed ? 1 : current.Progress, FinishedAt = DateTimeOffset.UtcNow, Error = error });
            _completion.TrySetResult(snapshot);
        }

        private HubTaskSnapshot Update(Func<HubTaskSnapshot, HubTaskSnapshot> update)
        {
            HubTaskSnapshot snapshot;
            lock (_gate)
            {
                if (_snapshot.FinishedAt.HasValue) return _snapshot;
                snapshot = _snapshot = update(_snapshot);
            }
            _changed(snapshot);
            return snapshot;
        }

    }
}
