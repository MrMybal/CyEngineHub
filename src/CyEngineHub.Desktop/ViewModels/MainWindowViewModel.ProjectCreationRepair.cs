using System.Windows.Input;
using CyEngineHub.Projects.Creation;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    // A repair belongs to this draft and this engine. Never mutate the saved profile or INI overrides.
    private sealed class ProjectPluginRepair
    {
        public HashSet<string> Omit { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Restore { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool HasChanges => Omit.Count + Restore.Count > 0;
        public string Describe(bool applied) => string.Join(" · ", new[]
        {
            Omit.Count > 0 ? (applied ? "Création sans " : "Ignorer ") + string.Join(", ", Omit) : null,
            Restore.Count > 0 ? (applied ? "Réactivation de " : "Réactiver ") + string.Join(", ", Restore) : null,
        }.OfType<string>());

        public ProjectConfigurationProfile Apply(ProjectConfigurationProfile profile) => profile with
        {
            EnabledPlugins = profile.EnabledPlugins.Where(name => !Omit.Contains(name))
                .Union(Restore, StringComparer.OrdinalIgnoreCase).ToArray(),
            DisabledPlugins = profile.DisabledPlugins.Where(name => !Restore.Contains(name)).ToArray(),
        };
    }

    private ProjectPluginRepair _pendingProjectRepair = new();
    private ProjectPluginRepair _appliedProjectRepair = new();
    private string _projectPluginScanError = string.Empty;
    private string? _blockingFeaturePack;
    private string? _blockingPlugin;
    private enum CreationAction { None, Scan, Repair, Features, Plugins, Ini, Undo }
    private CreationAction _creationAction;

    public ICommand RepairProjectCreationCommand { get; private set; } = null!;
    public string ProjectCreationBlockReason { get; private set; } = string.Empty;
    public bool CanCreateProjectConfiguration => ProjectCreationBlockReason.Length == 0;
    public string ProjectCreationNotice { get; private set; } = string.Empty;
    public string ProjectCreationNoticeColor => CanCreateProjectConfiguration ? "#52D1A2" : "#F5A623";
    public string CreateProjectToolTip { get; private set; } = string.Empty;
    public bool HasProjectCreationAction => _creationAction != CreationAction.None;
    public string ProjectCreationActionLabel => _creationAction switch
    {
        CreationAction.Scan => "Relancer l’analyse",
        CreationAction.Repair => "Corriger automatiquement",
        CreationAction.Features => "Voir les fonctionnalités",
        CreationAction.Plugins => "Voir les plugins",
        CreationAction.Ini => "Voir l’erreur INI",
        CreationAction.Undo => "Annuler la correction",
        _ => string.Empty,
    };
    public string ProjectCreationActionHint { get; private set; } = string.Empty;

    private void RefreshProjectCreationFeedback()
    {
        var engine = SelectedProjectCreationEngine;
        var action = CreationAction.None;
        var reason = string.Empty;
        var hint = string.Empty;
        if (IsUnrealProjectCreation)
        {
            if (engine is null)
                reason = "Sélectionnez un moteur installé dans l’onglet Projet & profil.";
            else if (!UseEnginePluginDefaults && IsProjectCreationPluginLoading)
                reason = $"Analyse des plugins de {engine.Version} en cours. Attendez la fin de l’analyse.";
            else if (!UseEnginePluginDefaults && _projectCreationEnginePlugins.Length == 0)
            {
                reason = _projectPluginScanError.Length > 0 ? _projectPluginScanError :
                    $"Aucun plugin détecté dans {engine.Version}. Vérifiez le dossier du moteur.";
                action = CreationAction.Scan;
                hint = "Rechercher à nouveau les plugins dans le moteur sélectionné.";
            }
            else if (ProjectCompositionIssues.Length > 0)
            {
                reason = ProjectCompositionIssues;
                if (_pendingProjectRepair.HasChanges)
                {
                    action = CreationAction.Repair;
                    hint = _pendingProjectRepair.Describe(applied: false) + " pour ce projet uniquement.\nLe profil et le moteur resteront intacts.";
                }
                else if (_blockingFeaturePack is not null)
                {
                    action = CreationAction.Features;
                    hint = $"Décochez « {_blockingFeaturePack} » ou choisissez un moteur compatible.";
                }
                else
                {
                    action = CreationAction.Plugins;
                    hint = "Vérifiez le plugin concerné ou choisissez un moteur compatible.";
                }
            }
            else if (_projectIniPreviewError.Length > 0)
                reason = "Génération INI impossible. Vérifiez le profil et les packs.\n" + _projectIniPreviewError;
            else if (ProjectCreationIniDocuments.FirstOrDefault(document => document.Error.Length > 0) is { } invalid)
            {
                reason = invalid.Error.Contains(invalid.FileName, StringComparison.OrdinalIgnoreCase) ? invalid.Error : $"{invalid.FileName} · {invalid.Error}";
                action = CreationAction.Ini;
                hint = "Ouvrir le fichier concerné pour le corriger ou réinitialiser ce fichier.";
            }
            else if (!UseEnginePluginDefaults && _appliedProjectRepair.HasChanges)
            {
                action = CreationAction.Undo;
                hint = "Rétablir la configuration précédente sans perdre vos modifications manuelles.";
            }
        }

        _creationAction = action;
        ProjectCreationBlockReason = reason;
        ProjectCreationActionHint = hint;
        ProjectCreationNotice = reason.Length > 0
            ? "Création bloquée · " + reason.Split('\n')[0].TrimEnd()
            : action == CreationAction.Undo ? "Correction appliquée · " + _appliedProjectRepair.Describe(applied: true) : string.Empty;
        CreateProjectToolTip = reason.Length == 0 ? "Créer le projet dans un nouveau dossier." :
            $"Création bloquée · {engine?.Version ?? "Unreal Engine"}\n{reason}" +
            (hint.Length == 0 ? string.Empty : $"\n{ProjectCreationActionLabel} — {hint}");
        OnPropertyChanged(nameof(CanCreateProjectConfiguration));
        OnPropertyChanged(nameof(ProjectCreationBlockReason));
        OnPropertyChanged(nameof(ProjectCreationNotice));
        OnPropertyChanged(nameof(ProjectCreationNoticeColor));
        OnPropertyChanged(nameof(CreateProjectToolTip));
        OnPropertyChanged(nameof(HasProjectCreationAction));
        OnPropertyChanged(nameof(ProjectCreationActionLabel));
        OnPropertyChanged(nameof(ProjectCreationActionHint));
    }

    private async Task RepairProjectCreationAsync()
    {
        switch (_creationAction)
        {
            case CreationAction.Scan when SelectedProjectCreationEngine is { } engine:
                await RefreshProjectCreationEnginePluginsAsync(engine.Engine).ConfigureAwait(true);
                break;
            case CreationAction.Repair:
                _appliedProjectRepair.Omit.UnionWith(_pendingProjectRepair.Omit);
                _appliedProjectRepair.Restore.UnionWith(_pendingProjectRepair.Restore);
                RecomposeProjectConfiguration();
                break;
            case CreationAction.Undo:
                _appliedProjectRepair = new();
                RecomposeProjectConfiguration();
                break;
            case CreationAction.Features:
                ProjectCreatorTabIndex = 1;
                break;
            case CreationAction.Plugins:
                ProjectCreatorTabIndex = 2;
                ProjectCreationPluginSearchQuery = _blockingPlugin ?? string.Empty;
                ShowActiveProjectCreationPluginsOnly = false;
                SelectedProjectCreationPluginCategory = "Toutes les catégories";
                break;
            case CreationAction.Ini:
                ProjectCreatorTabIndex = 3;
                SelectedProjectIniDocument = ProjectCreationIniDocuments.FirstOrDefault(document => document.Error.Length > 0);
                break;
        }
    }
}
