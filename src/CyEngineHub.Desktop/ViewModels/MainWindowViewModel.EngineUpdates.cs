using System.Windows.Input;
using CyEngineHub.Core.Marketplaces;
using CyEngineHub.Core.Tasks;
using CyEngineHub.Epic.Acquisition;
using CyEngineHub.Unreal.Detection;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private AsyncRelayCommand? _checkOfficialEngineUpdatesCommand;
    private bool _isCheckingOfficialEngineUpdates;
    private string _officialEngineUpdateSummary = "Les révisions officielles se vérifient avec la connexion Epic/Fab.";
    private readonly Dictionary<string, (EpicEngineBuild? Build, DateTimeOffset Checked)> _officialBuildCache = new(StringComparer.Ordinal);
    private EngineCardViewModel? _pendingEngineUpdate;
    private readonly Dictionary<string, Guid> _engineChangeTasks = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _updatingEnginePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, EpicEnginePatchPlan> _enginePatchPlans = new(StringComparer.OrdinalIgnoreCase);
    internal EpicEnginePatchPlan? GetEnginePatchPlan(string path) => _enginePatchPlans.GetValueOrDefault(path);
    public bool IsEngineUpdateConfirmationVisible => _pendingEngineUpdate is not null;
    public string EngineUpdateConfirmationText => _pendingEngineUpdate is { } engine
        ? $"Mettre à jour {engine.DisplayName} ({engine.VersionLabel}) dans {engine.Path} ? {engine.OfficialUpdateLabel}. Fermez l’éditeur et les compilations utilisant ce moteur. Seules les plages modifiées et leurs données de retour arrière sont préparées, sans copie complète des fichiers moteur ; les composants installés et les fichiers personnels sont conservés."
        : string.Empty;
    public bool CanUpdateSelectedOfficialEngine => SelectedEngineDetails is { IsOfficialEpic: true, OfficialUpdateAvailable: true, IsInstallationAvailable: true } engine && !_updatingEnginePaths.Contains(engine.Path) && IsDirectFabConnected && !IsEngineUninstallActive;
    public ICommand RequestOfficialEngineUpdateCommand => new RelayCommand(() => RequestOfficialEngineUpdate(SelectedEngineDetails), () => CanUpdateSelectedOfficialEngine);
    public ICommand CancelOfficialEngineUpdateCommand => new RelayCommand(() => { _pendingEngineUpdate = null; OnPropertyChanged(nameof(IsEngineUpdateConfirmationVisible)); });
    public ICommand ConfirmOfficialEngineUpdateCommand => new AsyncRelayCommand(ConfirmOfficialEngineUpdateAsync, () => _pendingEngineUpdate is not null, ShowError);

    public void RequestOfficialEngineUpdate(EngineCardViewModel? engine)
    {
        if (engine is not { IsOfficialEpic: true, OfficialUpdateAvailable: true, IsInstallationAvailable: true } || _updatingEnginePaths.Contains(engine.Path) || IsEngineUninstallActive) return;
        OpenUnrealEngineDetails(engine);
        _pendingEngineUpdate = engine;
        OnPropertyChanged(nameof(IsEngineUpdateConfirmationVisible));
        OnPropertyChanged(nameof(EngineUpdateConfirmationText));
    }

    private Task ConfirmOfficialEngineUpdateAsync()
    {
        var engine = _pendingEngineUpdate ?? throw new InvalidOperationException("Aucun moteur à mettre à jour.");
        if (!IsDirectFabConnected) throw new InvalidOperationException("Connectez Epic pour mettre à jour ce moteur.");
        CancelOfficialEngineUpdateCommand.Execute(null);
        return QueueEngineChangeAsync(engine, null);
    }

    private void NotifyEngineChangeCommands()
    {
        OnPropertyChanged(nameof(CanUpdateSelectedOfficialEngine));
        ((RelayCommand)ToggleEngineInstallationEditCommand).NotifyCanExecuteChanged();
        _updateSelectedEngineComponentsCommand.NotifyCanExecuteChanged();
    }

    private void ShowEngineChangeStatus(TaskItemViewModel row)
    {
        if (IsEngineInstallationEditing || SelectedEngineDetails is not { } selected ||
            !_engineChangeTasks.TryGetValue(selected.Path, out var id) || row.Id != id) return;
        var section = row.IsDownload ? "Téléchargements" : "Actions";
        EngineComponentUpdateStatus = row.TaskStatus switch
        {
            HubTaskStatus.Queued => $"{section} · {row.Title} · {(string.IsNullOrEmpty(row.Message) ? "En attente" : row.Message)}",
            HubTaskStatus.Running => $"{section} · {row.ProgressLabel} · {row.Message}",
            HubTaskStatus.Failed => $"Échec · {row.Message} Reprise disponible dans {section}.",
            HubTaskStatus.Canceled => $"Opération annulée. Reprise disponible dans {section}.",
            _ => row.Message
        };
    }

    // Only the scheduler serializes changes. Capture the target and selection before
    // any await so another engine can be edited while this one waits or runs.
    private async Task QueueEngineChangeAsync(EngineCardViewModel engine, string[]? components)
    {
        if (IsEngineUninstallActive) throw new InvalidOperationException("Une désinstallation est en cours.");
        var path = engine.Path;
        if (!_updatingEnginePaths.Add(path)) return;
        var branch = $"{engine.Engine.Version.Major}.{engine.Engine.Version.Minor}";
        var patch = components is null;
        var title = components is null ? $"Mettre à jour {engine.DisplayName}"
            : $"Modifier {engine.DisplayName} · {string.Join(", ", components.Select(ComponentName))}";

        static string ComponentName(string id) => id switch
        {
            "ios" => "iOS", "mac" => "Mac", "android" => "Android", "linux" => "Linux",
            "source" => "Source", "symbols" => "Symboles", "metahuman" => "MetaHuman", _ => id
        };
        try
        {
            if (patch) _enginePatchPlans.TryRemove(path, out _);
            var handle = _taskScheduler.Enqueue(new HubTaskDefinition(
                "Moteurs · Epic", title, [EngineTaskLink(path, engine.DisplayName)],
                async (context, token) =>
                {
                    context.ReportIndeterminate("Recherche du manifeste Epic…");
                    var releases = await _epicBinaryEngineBackend.GetAvailableReleasesAsync(token).ConfigureAwait(false);
                    var release = releases.FirstOrDefault(item =>
                        NormalizeEngineVersion(item.Version).Equals(NormalizeEngineVersion(branch), StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException($"Aucun manifeste Epic disponible pour Unreal Engine {branch}.");
                    var transfer = new DownloadProgressText();
                    string? patchSummary = null;
                    var progress = new ScheduledEngineProgress(value =>
                    {
                        if (value.PatchPlan is { } plan) { patchSummary = plan.DisplayText; _enginePatchPlans[path] = plan; }
                        var message = value.IsTransferring
                            ? transfer.Format(value.Message, value.DownloadedBytes, value.TotalBytes, value.CachedBytes)
                            : value.Message;
                        var detail = patchSummary is null || value.Message == patchSummary ? message : patchSummary + "\n" + message;
                        var stage = value.IsTransferring ? "Téléchargement" : value.Stage;
                        if (stage is null) context.Report(value.Fraction, detail);
                        else context.ReportStage(stage, value.DisplayFraction, detail);
                    }, context.BeginInstallationAsync);
                    if (components is null)
                    {
                        await _epicBinaryEngineBackend.UpdateAsync(release, path, progress, token).ConfigureAwait(false);
                        context.Report(1, "Moteur mis à jour et vérifié.");
                    }
                    else
                    {
                        var result = await _epicBinaryEngineBackend.UpdateComponentsAsync(release, path, components, progress, token).ConfigureAwait(false);
                        context.Report(1, $"{result.InstalledFileCount:N0} fichier(s) installé(s) et vérifié(s) · build {result.BuildVersion}.");
                    }
                })
            {
                IsDownload = true
            });
            if (_engineChangeTasks.TryGetValue(path, out var previous) && _taskRows.TryGetValue(previous, out var oldRow))
                oldRow.MarkSuperseded();
            _engineChangeTasks[path] = handle.Id;
            ApplyTaskRow(_taskScheduler.GetSnapshot(handle.Id));
            NotifyActivityQueues();
            if (SelectedEngineDetails is { } selected && SameWorkspaceKey(selected.Path, path))
                SetEngineInstallationEditing(false);
            StatusMessage = $"{title} · ajouté aux téléchargements.";
            var completed = await handle.Completion.ConfigureAwait(true);
            ApplyTaskRow(completed);
            NotifyActivityQueues();
            var row = _taskRows[handle.Id];
            if (completed.Status != HubTaskStatus.Completed)
            {
                row.SetRetry(new AsyncRelayCommand(() =>
                {
                    var current = Engines.FirstOrDefault(item => SameWorkspaceKey(item.Path, path) && item.IsOfficialEpic)
                        ?? throw new InvalidOperationException("Cette installation n’est plus disponible.");
                    if (components is not null) return QueueEngineChangeAsync(current, components);
                    RequestOfficialEngineUpdate(current);
                    return Task.CompletedTask;
                }, () => !_updatingEnginePaths.Contains(path) && _engineChangeTasks.GetValueOrDefault(path) == handle.Id, ShowError));
                StatusMessage = $"{row.Status} · {title} · {completed.Error ?? "Cache vérifié conservé."}";
                return;
            }
            if (patch)
            {
                _officialBuildCache.Remove(branch);
                await RefreshCatalogAsync().ConfigureAwait(true);
            }
            var refreshed = Engines.FirstOrDefault(item => SameWorkspaceKey(item.Path, path));
            if (!patch) refreshed?.RefreshInstallationOptions();
            if (SelectedEngineDetails is { } currentEngine && SameWorkspaceKey(currentEngine.Path, path))
            {
                if (refreshed is not null) SelectedEngineDetails = refreshed;
                RefreshSelectedEngineToolchains();
            }
            StatusMessage = $"{engine.DisplayName} · {row.Message}";
        }
        finally
        {
            _updatingEnginePaths.Remove(path);
            NotifyEngineChangeCommands();
        }
    }

    public bool IsCheckingOfficialEngineUpdates => _isCheckingOfficialEngineUpdates;
    public string OfficialEngineUpdateSummary => _officialEngineUpdateSummary;
    public ICommand CheckOfficialEngineUpdatesCommand => _checkOfficialEngineUpdatesCommand ??=
        new AsyncRelayCommand(() => CheckEngineUpdatesAsync(), () => !_isCheckingOfficialEngineUpdates && !EngineGitBusy, ShowError);

    public string GitEngineUpdateSummary { get; private set; } = "Git / GitHub · en attente du catalogue";

    private async Task CheckEngineUpdatesAsync(HashSet<string>? selected = null)
    {
        try
        {
            await Task.WhenAll(CheckOfficialEngineUpdatesAsync(true, selected), CheckGitEnginesAsync(selected)).ConfigureAwait(true);
        }
        catch (Exception error) { ShowError(error); }
    }

    private async Task CheckGitEnginesAsync(HashSet<string>? selected)
    {
        if (!IsGitConnectionEnabled)
        {
            GitEngineUpdateSummary = "Git / GitHub · service désactivé";
            return;
        }
        if (EngineGitBusy) return;
        EngineGitBusy = true;
        if (selected == null) GitEngineUpdateSummary = "Git / GitHub · recherche des branches suivies…";
        try
        {
            var candidates = Engines.Where(card => !card.IsOfficialEpic && card.IsInstallationAvailable &&
                (selected is null || selected.Contains(card.Path))).ToArray();
            var repositories = await Task.Run(() => candidates.Where(card =>
                Directory.Exists(Path.Combine(card.Path, ".git")) || File.Exists(Path.Combine(card.Path, ".git"))).ToArray()).ConfigureAwait(true);
            if (repositories.Length == 0 && selected != null) return;
            var updates = 0;
            var unknown = 0;
            foreach (var card in repositories)
            {
                GitEngineUpdateSummary = $"Git / GitHub · vérification de {card.DisplayName}…";
                await InspectEngineGitAsync(card, true).ConfigureAwait(true);
                if (card.EngineGitStatus is not { RemoteChecked: true } result || card.EngineGitMessage.Length > 0) unknown++;
                else if (result.Status.Behind > 0) updates++;
            }
            var scope = selected == null ? "Git / GitHub" : "Git / GitHub · sélection";
            GitEngineUpdateSummary = repositories.Length == 0 ? "Git / GitHub · aucun dépôt moteur" :
                $"{scope} · {DateTime.Now:HH:mm} · {repositories.Length} dépôt(s) · {updates} à mettre à jour · {unknown} non vérifiable(s)";
        }
        finally
        {
            EngineGitBusy = false;
            _checkOfficialEngineUpdatesCommand?.NotifyCanExecuteChanged();
        }
    }

    private bool _initializingEngineInventory;
    private void QueueOfficialEngineUpdateCheck()
    {
        if (!_initializingEngineInventory && IsDirectFabConnected && Engines.Any(item => item.IsOfficialEpic)) _ = CheckOfficialEngineUpdatesAsync(false);
    }
    private async Task CheckOfficialEngineUpdatesAsync(bool force, HashSet<string>? selectedPaths = null)
    {
        if (_isCheckingOfficialEngineUpdates) return;
        var official = Engines.Where(item => item.IsOfficialEpic && (selectedPaths is null || selectedPaths.Contains(item.Path))).ToArray();
        if (official.Length == 0)
        {
            if (selectedPaths is null) _officialEngineUpdateSummary = "Epic · aucun moteur officiel";
            return;
        }
        if (!IsDirectFabConnected)
        {
            foreach (var engine in official) engine.ApplyOfficialUpdate("Connexion Epic requise", false);
            SetProperty(ref _officialEngineUpdateSummary, "Connectez Epic/Fab pour vérifier les révisions officielles.", nameof(OfficialEngineUpdateSummary));
            return;
        }
        foreach (var card in official) card.ApplyOfficialUpdate("Vérification Epic…", false);
        SetProperty(ref _isCheckingOfficialEngineUpdates, true, nameof(IsCheckingOfficialEngineUpdates));
        _checkOfficialEngineUpdatesCommand?.NotifyCanExecuteChanged();
        SetProperty(ref _officialEngineUpdateSummary, "Vérification des révisions officielles…", nameof(OfficialEngineUpdateSummary));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var present = await Task.Run(() => official.Where(item => item.IsInstallationAvailable && EngineCatalogValidation.IsPresent(item.Engine))
                .ToDictionary(item => item, item => EpicInstallManifest.HubBuildVersion(item.Engine)), timeout.Token).ConfigureAwait(true);
            foreach (var engine in official.Except(present.Keys)) engine.ApplyOfficialUpdate("Installation absente ou indisponible", false);
            official = present.Keys.ToArray();
            IReadOnlyList<EpicBinaryEngineRelease>? releases = null;
            var checkedAt = DateTimeOffset.UtcNow;
            foreach (var branch in official.Select(item => $"{item.Engine.Version.Major}.{item.Engine.Version.Minor}").Distinct(StringComparer.Ordinal))
            {
                EpicEngineBuild? build = null;
                try
                {
                    if (!force && _officialBuildCache.TryGetValue(branch, out var cached) && DateTimeOffset.UtcNow - cached.Checked < TimeSpan.FromMinutes(cached.Build is null ? 2 : 30))
                    {
                        build = cached.Build;
                        if (cached.Checked < checkedAt) checkedAt = cached.Checked;
                    }
                    else
                    {
                        releases ??= await _epicBinaryEngineBackend.GetAvailableReleasesAsync(timeout.Token).ConfigureAwait(true);
                        var release = releases.FirstOrDefault(item => Version.TryParse(item.Version, out var version) && $"{version.Major}.{version.Minor}" == branch);
                        if (release is not null) build = await _epicBinaryEngineBackend.GetLatestBuildAsync(release, timeout.Token).ConfigureAwait(true);
                        _officialBuildCache[branch] = (build, DateTimeOffset.UtcNow);
                    }
                    foreach (var engine in official.Where(item => $"{item.Engine.Version.Major}.{item.Engine.Version.Minor}" == branch))
                    {
                        var version = engine.Engine.Version;
                        var local = new Version(version.Major, version.Minor, version.Patch);
                        var receipt = present[engine] is { } recorded ? EpicEngineBuild.Parse(recorded) : null;
                        var changelist = receipt?.Version == local && receipt.Changelist is { } clInstalled &&
                            clInstalled > engine.Engine.Changelist.GetValueOrDefault() ? clInstalled : engine.Engine.Changelist;
                        var newer = build?.IsNewerThan(local, changelist);
                        var label = newer switch { true => $"Mise à jour : {build!.Version}", false => "À jour", _ => "Révision non vérifiable" };
                        if (newer == true && build!.Version?.Build == version.Patch && build.Changelist is { } cl) label += $" · CL {cl}";
                        engine.ApplyOfficialUpdate(label, newer == true);
                    }
                }
                catch (Exception)
                {
                    foreach (var engine in official.Where(item => $"{item.Engine.Version.Major}.{item.Engine.Version.Minor}" == branch))
                        engine.ApplyOfficialUpdate("Vérification indisponible", false);
                }
            }
            foreach (var checkedCard in official)
            {
                var current = Engines.FirstOrDefault(card => card.IsOfficialEpic && card.Path == checkedCard.Path &&
                    card.Engine.Version == checkedCard.Engine.Version && card.Engine.Changelist == checkedCard.Engine.Changelist);
                if (current != null && current != checkedCard) current.ApplyOfficialUpdate(checkedCard.OfficialUpdateLabel, checkedCard.OfficialUpdateAvailable);
            }
            var count = Engines.Count(item => item.IsOfficialEpic && item.OfficialUpdateAvailable);
            var unknown = Engines.Count(item => item.IsOfficialEpic && item.OfficialUpdateLabel != "À jour" && !item.OfficialUpdateAvailable);
            SetProperty(ref _officialEngineUpdateSummary, $"Epic · {checkedAt.ToLocalTime():HH:mm} · {count} à mettre à jour · {unknown} non vérifiable(s)", nameof(OfficialEngineUpdateSummary));
        }
        finally
        {
            SetProperty(ref _isCheckingOfficialEngineUpdates, false, nameof(IsCheckingOfficialEngineUpdates));
            _checkOfficialEngineUpdatesCommand?.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(CanUpdateSelectedOfficialEngine));
        }
    }
}
