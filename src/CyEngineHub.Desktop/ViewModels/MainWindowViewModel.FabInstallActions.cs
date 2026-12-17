using System.Windows.Input;
using CyEngineHub.Core.Tasks;
using CyEngineHub.Fab.Installation;
using CyEngineHub.Fab.Remote;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private bool _isFabTargetInstallationActive;
    private int _fabTargetInstallationCount;
    private bool _bypassFabInstallChecks;
    private string _fabInstallActionError = string.Empty;

    public bool BypassFabInstallChecks
    {
        get => _bypassFabInstallChecks;
        set
        {
            if (!SetProperty(ref _bypassFabInstallChecks, value)) return;
            (InstallSelectedFabVersionsCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(FabInstallActionLabel));
            OnPropertyChanged(nameof(FabInstallActionStatus));
        }
    }

    public string FabInstallActionLabel => BypassFabInstallChecks ? "Installer quand même" : "Installer dans les cibles";

    public bool IsFabTargetInstallationActive
    {
        get => _isFabTargetInstallationActive;
        private set
        {
            if (!SetProperty(ref _isFabTargetInstallationActive, value)) return;
            (InstallSelectedFabVersionsCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(FabInstallActionStatus));
        }
    }

    public string FabInstallActionError
    {
        get => _fabInstallActionError;
        private set => SetProperty(ref _fabInstallActionError, value);
    }

    private const string HiddenTargetsMessage = "Des cibles cochées sont masquées. Cliquez sur « Voir la sélection » pour vérifier les chemins avant l’installation.";
    public ICommand RevealFabInstallTargetsCommand { get; }
    public bool HasHiddenFabInstallTargets => FabInstallTargets.Any(target => target.IsSelected && !target.IsVisible);
    public string FabInstallTargetResultsLabel =>
        $"{FilteredFabInstallTargets.Count:N0} résultat(s) · {FabInstallTargets.Count(target => target.IsSelected):N0} cochée(s) · {FabInstallTargets.Count(target => target.IsSelected && !target.IsVisible):N0} masquée(s)";

    private void NotifyFabTargetSelection()
    {
        OnPropertyChanged(nameof(FabInstallTargetResultsLabel));
        OnPropertyChanged(nameof(HasHiddenFabInstallTargets));
        OnPropertyChanged(nameof(FabInstallActionStatus));
        (InstallSelectedFabVersionsCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void RevealFabInstallTargets()
    {
        FabInstallTargetSearchQuery = string.Empty;
        ShowOnlyCompatibleFabTargets = false;
        ShowFabProjectInstallTargets = true;
        ShowFabEngineInstallTargets = true;
        FilteredFabInstallTargets.ReplaceWith(FilteredFabInstallTargets.OrderByDescending(target => target.IsSelected).ToArray());
    }

    private void ApplyFabInstallTargetFilter()
    {
        var query = FabInstallTargetSearchQuery.Trim();
        var filtered = new List<FabInstallTargetOptionViewModel>();
        foreach (var target in FabInstallTargets)
        {
            target.IsVisible = (!ShowOnlyCompatibleFabTargets ||
                                target.IsCompatible ||
                                target.CanUseVersionBridge) &&
                               (!target.IsProject || ShowFabProjectInstallTargets) &&
                               (!target.IsEngine || ShowFabEngineInstallTargets) &&
                               (query.Length == 0 ||
                                target.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                target.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                target.EngineVersion.Contains(query, StringComparison.OrdinalIgnoreCase));
            if (target.IsVisible)
            {
                filtered.Add(target);
            }
        }
        FilteredFabInstallTargets.ReplaceWith(filtered
            .OrderBy(target => target.IsProject ? 0 : 1)
            .ThenBy(target => target.Name, StringComparer.OrdinalIgnoreCase));
        NotifyFabTargetSelection();
    }

    private static FabInstallTargetOptionViewModel[][] PlanFabTargets(
        FabInstallVersionOptionViewModel[] versions, FabInstallTargetOptionViewModel[] targets, bool editorSafe, bool force)
    {
        bool CanDispatch(RemoteFabProjectVersion version, FabInstallTargetOptionViewModel target) =>
            editorSafe ? IsFabVersionRecommendedForTarget(version, target) :
            force ? target.SelectedInstallationScript is not null :
            CanInstallFabVersionIntoTarget(version, target) &&
            (targets.Length == 1 || IsFabVersionCompatibleWithTarget(version, target) ||
                !versions.Any(option => IsFabVersionCompatibleWithTarget(option.Version, target)));

        return versions.Select(option => targets.Where(target => CanDispatch(option.Version, target)).ToArray()).ToArray();
    }

    public string FabInstallActionStatus => HasHiddenFabInstallTargets ? HiddenTargetsMessage : BypassFabInstallChecks
        ? "Forçage activé : les refus préalables du Hub sont ignorés. Votre méthode et ses options sont exécutées telles quelles ; les tâches sont placées dans Actions."
        : IsFabTargetInstallationActive
        ? "Installations en cours : les nouvelles cibles indépendantes peuvent démarrer en parallèle. Les projets, packs partagés et disques sont protégés."
        : IsEpicBusy
            ? "Une actualisation Epic/Fab est en cours. Cochez « Forcer l’installation avec la méthode choisie » pour lancer votre installation sans attendre."
            : "Pour passer outre les refus préalables, cochez « Forcer l’installation avec la méthode choisie ».";

    private void ShowFabInstallActionError(Exception exception)
    {
        FabInstallActionError = exception.Message;
        ShowError(exception);
    }

    private async Task InstallSelectedFabVersionsIntoTargetsAsync(Action<HubTaskHandle>? onQueued = null, bool editorSafe = false, bool force = false)
    {
        if (editorSafe && force) throw new InvalidOperationException("L’installation forcée n’est disponible que depuis le Hub, pas depuis le pont éditeur.");
        FabInstallActionError = string.Empty;
        _fabTargetInstallationCount++;
        IsFabTargetInstallationActive = true;
        try
        {
            await InstallSelectedFabVersionsIntoTargetsCoreAsync(onQueued, editorSafe, force).ConfigureAwait(true);
        }
        finally
        {
            IsFabTargetInstallationActive = --_fabTargetInstallationCount > 0;
            IsFabDownloadActive = IsFabTargetInstallationActive || _fabVersionDownloads.Any(item => !item.IsTerminal);
        }
    }

    private FabInstallTargetOptionViewModel SnapshotFabInstallTarget(
        FabInstallTargetOptionViewModel target, RemoteFabProjectVersion? version)
    {
        var selected = target.SelectedInstallationScript;
        if (selected is null) return target;
        var direct = version is not null && target.UseMixedPackMethods &&
            (MinimumPackVersion(version) is not { } minimum || minimum <= ParseEngineVersion(target.EngineVersion));
        var scriptId = direct ? UnrealContentPackInstallationScript.ScriptId : selected.Id;
        var script = _fabInstallationScripts.Find(scriptId)
            ?? throw new InvalidOperationException($"Le script sélectionné {selected.DisplayName} est introuvable.");
        // Keep the exact method/options chosen at click time, including while another job runs.
        return new(target.Id, target.Name, target.Kind, target.Path, target.EngineVersion, target.IsCompatible,
            target.IgnoresEngineCompatibility, target.ContentKind, [script], scriptId,
            direct ? target.SavedDirectPackOptions : target.GetInstallationConfiguration(),
            target.Project, target.Engine) { IsSelected = true };
    }
}
