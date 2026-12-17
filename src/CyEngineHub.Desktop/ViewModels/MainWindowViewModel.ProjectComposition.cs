using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using CyEngineHub.Engines;
using CyEngineHub.Projects.Creation;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private const string ProjectFeaturePacksSetting = "projects.creation.feature-packs.v1";
    private readonly List<ProjectFeaturePack> _customProjectFeaturePacks = [];
    private readonly Dictionary<string, bool> _manualProjectPlugins = new(StringComparer.OrdinalIgnoreCase);
    private ProjectConfigurationProfile? _effectiveProjectProfile;
    private bool _isRecomposingProject;
    private int _projectCreatorTabIndex;
    private bool _isEditingProjectFeaturePack;
    private string? _editingFeaturePackId;
    private string? _duplicatedFeaturePackId;
    private bool _projectProfileDisableEnginePluginsByDefault;
    private ProjectIniDocumentViewModel? _selectedProjectIniDocument;
    private string _newProjectIniFileName = "DefaultEngine.ini";
    private string _projectCompositionIssues = string.Empty;
    private bool _isProjectCreationPluginLoading;
    private string _projectIniPreviewError = string.Empty;

    public ObservableCollection<ProjectFeaturePackOptionViewModel> ProjectCreationFeaturePacks { get; } = [];
    public ObservableCollection<ProjectIniDocumentViewModel> ProjectCreationIniDocuments { get; } = [];
    public int ProjectCreatorTabIndex { get => _projectCreatorTabIndex; set => SetProperty(ref _projectCreatorTabIndex, value); }
    public ICommand NewProjectFeaturePackCommand { get; private set; } = null!;
    public ICommand ResetProjectCompositionCommand { get; private set; } = null!;
    public ICommand ResetProjectIniDocumentCommand { get; private set; } = null!;
    public ICommand AddProjectIniDocumentCommand { get; private set; } = null!;
    public ProjectIniDocumentViewModel? SelectedProjectIniDocument
    {
        get => _selectedProjectIniDocument;
        set => SetProperty(ref _selectedProjectIniDocument, value);
    }
    public string NewProjectIniFileName { get => _newProjectIniFileName; set => SetProperty(ref _newProjectIniFileName, value); }
    public string ProjectCompositionIssues
    {
        get => _projectCompositionIssues;
        private set => SetProperty(ref _projectCompositionIssues, value);
    }
    public bool IsProjectCreationPluginLoading
    {
        get => _isProjectCreationPluginLoading;
        private set
        {
            if (SetProperty(ref _isProjectCreationPluginLoading, value))
            {
                RefreshProjectCreationFeedback();
                OnPropertyChanged(nameof(ManagedProjectProfileEngineSummary));
            }
        }
    }
    private bool _useEnginePluginDefaults;
    public bool UseEnginePluginDefaults
    {
        get => IsUnrealProjectCreation && _useEnginePluginDefaults;
        set
        {
            if (!SetProperty(ref _useEnginePluginDefaults, value)) return;
            OnPropertyChanged(nameof(ProjectCreationPluginCompatibilitySummary));
            RecomposeProjectConfiguration();
        }
    }

    public string ProjectCompositionSummary =>
        $"{SelectedProjectCreationConfiguration?.Name ?? "Sans profil"} · {ProjectCreationFeaturePacks.Count(pack => pack.IsSelected)} pack(s) · " +
        (UseEnginePluginDefaults ? "Plugins par défaut du moteur" :
            $"{ProjectCreationPlugins.Count(plugin => plugin.IsActive)} plugins actifs, dépendances incluses") +
        $" · {ProjectCreationIniDocuments.Count} fichier(s) INI";
    public string ProjectPluginPolicySummary => UseEnginePluginDefaults
        ? "Unreal choisit les plugins actifs. Les réglages INI du profil et des packs restent appliqués."
        : _effectiveProjectProfile?.DisableEnginePluginsByDefault == true
        ? "Base minimale : plugins moteur désactivés par défaut. Seuls les choix explicites et leurs dépendances sont activés."
        : "Base moteur : les plugins activés par défaut restent hérités, sauf override du profil, des packs ou de vos choix.";
    public bool ProjectProfileDisableEnginePluginsByDefault
    {
        get => _projectProfileDisableEnginePluginsByDefault;
        set => SetProperty(ref _projectProfileDisableEnginePluginsByDefault, value);
    }
    public bool IsEditingProjectFeaturePack
    {
        get => _isEditingProjectFeaturePack;
        private set
        {
            if (SetProperty(ref _isEditingProjectFeaturePack, value))
            {
                OnPropertyChanged(nameof(ProjectProfileEditorTitle));
                OnPropertyChanged(nameof(ProjectProfileSaveLabel));
                OnPropertyChanged(nameof(ProjectProfileDeleteLabel));
                OnPropertyChanged(nameof(CanDeleteSelectedProjectProfile));
            }
        }
    }
    public string ProjectProfileEditorTitle => IsEditingProjectFeaturePack ? "ÉDITEUR DE PACK DE FONCTIONNALITÉS" : "ÉDITEUR DE PROFIL UNREAL";
    public string ProjectProfileSaveLabel => IsEditingProjectFeaturePack ? "Enregistrer le pack" : "Enregistrer le profil";
    public string ProjectProfileDeleteLabel => IsEditingProjectFeaturePack ? "Supprimer le pack" : "Supprimer le profil";

    private void InitializeProjectComposition()
    {
        NewProjectFeaturePackCommand = new RelayCommand(() =>
        {
            OpenNewProjectProfile();
            _editingFeaturePackId = null;
            _duplicatedFeaturePackId = null;
            IsEditingProjectFeaturePack = true;
            ProjectProfileName = "Nouveau pack de fonctionnalités";
            ProjectProfileDescription = "Plugins et réglages ajoutés par-dessus le profil.";
            OnPropertyChanged(nameof(CanDeleteSelectedProjectProfile));
        });
        RepairProjectCreationCommand = new AsyncRelayCommand(RepairProjectCreationAsync, onError: ShowError);
        ResetProjectCompositionCommand = new RelayCommand(ApplyProjectCreationPluginDefaults);
        ResetProjectIniDocumentCommand = new RelayCommand(() =>
        {
            if (SelectedProjectIniDocument is { } document) ProjectCreationIniDocuments.Remove(document);
            RebuildProjectIniPreview();
        });
        AddProjectIniDocumentCommand = new RelayCommand(() =>
        {
            try
            {
                var name = UnrealProjectIni.NormalizeFileName(NewProjectIniFileName);
                var document = ProjectCreationIniDocuments.FirstOrDefault(item => item.FileName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (document is null)
                {
                    document = new(name, "; Ajoutez [Section] puis Cle=Valeur." + Environment.NewLine, OnProjectIniEdited, isEdited: true);
                    ProjectCreationIniDocuments.Add(document);
                }
                SelectedProjectIniDocument = document;
                RecomposeProjectConfiguration();
            }
            catch (ArgumentException exception) { ShowError(exception); }
        });
        RebuildProjectFeaturePacks();
    }

    private void RebuildProjectFeaturePacks(string? selectId = null)
    {
        var selected = ProjectCreationFeaturePacks.Where(item => item.IsSelected).Select(item => item.Pack.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (_duplicatedFeaturePackId is not null) selected.Remove(_duplicatedFeaturePackId);
        if (selectId is not null) selected.Add(selectId);
        var order = ProjectCreationFeaturePacks.Select((item, index) => (item.Pack.Id, index))
            .ToDictionary(item => item.Id, item => item.index, StringComparer.OrdinalIgnoreCase);
        _isRecomposingProject = true;
        try
        {
            _appliedProjectRepair = new();
            ProjectCreationFeaturePacks.Clear();
            foreach (var pack in ProjectFeaturePacks.BuiltIn.Concat(_customProjectFeaturePacks)
                         .OrderBy(pack => order.GetValueOrDefault(pack.Id, int.MaxValue)))
            {
                ProjectCreationFeaturePacks.Add(new(pack, OnProjectPacksChanged, OpenProjectFeaturePack, MoveProjectFeaturePack)
                    { IsSelected = selected.Contains(pack.Id), Order = ProjectCreationFeaturePacks.Count + 1 });
            }
        }
        finally { _isRecomposingProject = false; }
        RecomposeProjectConfiguration();
    }

    private void MoveProjectFeaturePack(ProjectFeaturePackOptionViewModel pack, int delta)
    {
        var index = ProjectCreationFeaturePacks.IndexOf(pack);
        var next = index + delta;
        if (index < 0 || next < 0 || next >= ProjectCreationFeaturePacks.Count) return;
        ProjectCreationFeaturePacks.Move(index, next);
        for (var i = 0; i < ProjectCreationFeaturePacks.Count; i++) ProjectCreationFeaturePacks[i].Order = i + 1;
        OnProjectPacksChanged();
    }

    private void OnProjectPacksChanged()
    {
        _appliedProjectRepair = new();
        RecomposeProjectConfiguration();
    }

    private ProjectConfigurationProfile? ComposeProjectConfiguration()
    {
        var profile = SelectedProjectCreationConfiguration?.Profile;
        if (profile is null) return null;
        profile = profile with { EnabledPlugins = profile.EnabledPlugins.Concat(
            SelectedProjectCreationPreset?.Preset.DefaultPlugins ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() };
        return ProjectConfigurationComposer.Compose(profile,
            ProjectCreationFeaturePacks.Where(item => item.IsSelected).Select(item => item.Pack), _manualProjectPlugins,
            UseEnginePluginDefaults);
    }

    private void RecomposeProjectConfiguration()
    {
        if (_isRecomposingProject) return;
        _isRecomposingProject = true;
        try
        {
            _blockingPlugin = null;
            _blockingFeaturePack = null;
            _pendingProjectRepair = new();
            _effectiveProjectProfile = ComposeProjectConfiguration();
            if (UseEnginePluginDefaults)
            {
                // Keep the draft's choices intact for switching back. No inventory or dependency check
                // is required to let the engine resolve its own defaults.
                NewProjectPlugins = string.Empty;
                NewProjectDisabledPlugins = string.Empty;
                ProjectCompositionIssues = string.Empty;
                RebuildProjectIniPreview();
                OnPropertyChanged(nameof(ProjectPluginPolicySummary));
                return;
            }
            if (_effectiveProjectProfile is not null && _appliedProjectRepair.HasChanges)
                _effectiveProjectProfile = _appliedProjectRepair.Apply(_effectiveProjectProfile);
            var enabled = (_effectiveProjectProfile?.EnabledPlugins ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var disabled = (_effectiveProjectProfile?.DisabledPlugins ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
            NewProjectPlugins = string.Join(", ", enabled);
            NewProjectDisabledPlugins = string.Join(", ", disabled);
            var inventory = _projectCreationEnginePlugins.GroupBy(plugin => plugin.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
            var active = inventory.Values.Where(plugin => plugin.EnabledByDefault == true &&
                    _effectiveProjectProfile?.DisableEnginePluginsByDefault != true && !disabled.Contains(plugin.Name))
                .Select(plugin => plugin.Name).Concat(enabled).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var dependencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var issues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>(active);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (queue.TryDequeue(out var name))
            {
                if (!visited.Add(name)) continue;
                if (!inventory.TryGetValue(name, out var descriptor))
                {
                    if (inventory.Count > 0 && enabled.Contains(name))
                    {
                        var pack = ProjectCreationFeaturePacks.FirstOrDefault(item => item.IsSelected &&
                            item.Pack.EnabledPlugins.Contains(name, StringComparer.OrdinalIgnoreCase));
                        if (pack is not null)
                        {
                            _blockingFeaturePack ??= pack.Name;
                            issues.Add($"Le pack « {pack.Name} » exige {name}, absent du moteur.");
                        }
                        else
                        {
                            _blockingPlugin ??= name;
                            issues.Add($"{name} est absent du moteur sélectionné.");
                            if (_effectiveProjectProfile?.IsBuiltIn == true && !_manualProjectPlugins.ContainsKey(name))
                                _pendingProjectRepair.Omit.Add(name);
                        }
                    }
                    continue;
                }
                foreach (var dependency in descriptor.Dependencies.Where(item => item.Enabled))
                {
                    if (dependency.Optional && (!inventory.ContainsKey(dependency.Name) || disabled.Contains(dependency.Name))) continue;
                    dependencies.Add(dependency.Name);
                    if (!inventory.ContainsKey(dependency.Name))
                    {
                        _blockingPlugin ??= name;
                        issues.Add($"{name} nécessite {dependency.Name}, absent du moteur.");
                        continue;
                    }
                    if (disabled.Contains(dependency.Name))
                    {
                        _blockingPlugin ??= dependency.Name;
                        issues.Add($"{name} nécessite {dependency.Name}, actuellement désactivé.");
                        if (!_manualProjectPlugins.ContainsKey(dependency.Name))
                            _pendingProjectRepair.Restore.Add(dependency.Name);
                        continue;
                    }
                    if (active.Add(dependency.Name)) queue.Enqueue(dependency.Name);
                }
            }

            // Never omit a required dependency, even if the profile also listed it directly.
            _pendingProjectRepair.Omit.ExceptWith(dependencies);
            var existing = ProjectCreationPlugins.ToDictionary(option => option.Name, StringComparer.OrdinalIgnoreCase);
            var options = new List<ProjectProfilePluginOptionViewModel>();
            foreach (var name in inventory.Keys.Concat(enabled).Concat(disabled).Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(name => inventory.GetValueOrDefault(name)?.FriendlyName ?? name, StringComparer.CurrentCultureIgnoreCase))
            {
                var plugin = inventory.GetValueOrDefault(name);
                bool? state = _manualProjectPlugins.TryGetValue(name, out var manual) ? manual : null;
                var origin = _appliedProjectRepair.Restore.Contains(name) ? "Correction automatique" :
                    dependencies.Contains(name) ? "Dépendance d’un plugin actif" :
                    enabled.Contains(name) || disabled.Contains(name) ? "Profil / pack de fonctionnalités" :
                    _effectiveProjectProfile?.DisableEnginePluginsByDefault == true ? "Base minimale · désactivé" : "Valeur du moteur (héritée)";
                if (existing.TryGetValue(name, out var retained) &&
                    retained.FriendlyName == (plugin?.FriendlyName ?? name) &&
                    retained.Category == (plugin?.Category ?? "Absent") &&
                    retained.Source == (plugin?.SourceLabel ?? "Absent du moteur sélectionné"))
                {
                    retained.UpdateComposition(state, active.Contains(name) && !disabled.Contains(name), origin);
                    options.Add(retained);
                    continue;
                }
                var option = new ProjectProfilePluginOptionViewModel(name, plugin?.FriendlyName ?? name,
                    plugin?.Category ?? "Absent", plugin?.SourceLabel ?? "Absent du moteur sélectionné",
                    state, active.Contains(name) && !disabled.Contains(name), origin);
                option.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName != nameof(ProjectProfilePluginOptionViewModel.State) || _isRecomposingProject) return;
                    _appliedProjectRepair.Restore.Remove(option.Name);
                    if (option.State.HasValue) _manualProjectPlugins[option.Name] = option.State.Value;
                    else _manualProjectPlugins.Remove(option.Name);
                    RecomposeProjectConfiguration();
                };
                options.Add(option);
            }
            if (!ProjectCreationPlugins.SequenceEqual(options))
            {
                ProjectCreationPlugins.Clear();
                foreach (var option in options) ProjectCreationPlugins.Add(option);
            }
            var category = SelectedProjectCreationPluginCategory;
            var categories = ProjectCreationPlugins.Select(item => item.Category)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase)
                .Prepend("Toutes les catégories").ToArray();
            if (!ProjectCreationPluginCategories.SequenceEqual(categories)) ProjectCreationPluginCategories.ReplaceWith(categories);
            SelectedProjectCreationPluginCategory = ProjectCreationPluginCategories.Contains(category) ? category : "Toutes les catégories";
            ApplyProjectCreationPluginFilter();
            ProjectCompositionIssues = string.Join(Environment.NewLine, issues.Take(12));
            RebuildProjectIniPreview();
            UpdateProjectCreationPluginCompatibilitySummary();
            OnPropertyChanged(nameof(ProjectCreationPluginCount));
            OnPropertyChanged(nameof(ProjectCreationOverriddenPluginCount));
            OnPropertyChanged(nameof(ProjectCompositionSummary));
            OnPropertyChanged(nameof(ProjectPluginPolicySummary));
        }
        catch (ArgumentException exception)
        {
            _pendingProjectRepair = new();
            ProjectCompositionIssues = exception.Message;
            RefreshProjectCreationFeedback();
        }
        finally { _isRecomposingProject = false; }
    }

    private void RebuildProjectIniPreview()
    {
        if (!IsUnrealProjectCreation) return;
        var profile = _effectiveProjectProfile ?? ComposeProjectConfiguration();
        IReadOnlyDictionary<string, string> generated;
        try
        {
            generated = UnrealProjectIni.Generate(profile, NewProjectName.Trim(),
                SelectedProjectCreationPreset?.Preset.UsesLegacyRenderingProfile == true);
            _projectIniPreviewError = string.Empty;
        }
        catch (ArgumentException exception)
        {
            _projectIniPreviewError = exception.Message;
            RefreshProjectCreationFeedback();
            return;
        }
        var selected = SelectedProjectIniDocument?.FileName;
        foreach (var old in ProjectCreationIniDocuments.Where(item => !item.IsEdited && !generated.ContainsKey(item.FileName)).ToArray())
            ProjectCreationIniDocuments.Remove(old);
        foreach (var file in generated)
        {
            var document = ProjectCreationIniDocuments.FirstOrDefault(item => item.FileName.Equals(file.Key, StringComparison.OrdinalIgnoreCase));
            if (document is null) ProjectCreationIniDocuments.Add(new(file.Key, file.Value, OnProjectIniEdited));
            else document.UpdateGenerated(file.Value);
        }
        SelectedProjectIniDocument = ProjectCreationIniDocuments.FirstOrDefault(item => item.FileName == selected) ??
            ProjectCreationIniDocuments.FirstOrDefault();
        OnPropertyChanged(nameof(ProjectCompositionSummary));
        RefreshProjectCreationFeedback();
    }

    private void OnProjectIniEdited()
    {
        OnPropertyChanged(nameof(ProjectCompositionSummary));
        RefreshProjectCreationFeedback();
    }

    private async Task LoadProjectFeaturePacksAsync()
    {
        _customProjectFeaturePacks.Clear();
        var json = await _settings.GetAsync(ProjectFeaturePacksSetting).ConfigureAwait(true);
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var builtInIds = ProjectFeaturePacks.BuiltIn.Select(pack => pack.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                _customProjectFeaturePacks.AddRange((JsonSerializer.Deserialize<ProjectFeaturePack[]>(json) ?? [])
                    .Where(pack => !string.IsNullOrWhiteSpace(pack.Id) && !builtInIds.Contains(pack.Id)).Take(200)
                    .Select(pack => pack with { IsBuiltIn = false, EnabledPlugins = pack.EnabledPlugins ?? [],
                        DisabledPlugins = pack.DisabledPlugins ?? [], IniSettings = pack.IniSettings ?? [] }));
            }
            catch (JsonException exception) { AppendRawLog("WARN", "Projects/Features", exception.Message); }
        }
        RebuildProjectFeaturePacks();
    }

    private void OpenProjectFeaturePack(ProjectFeaturePackOptionViewModel option)
    {
        OpenNewProjectProfile();
        IsEditingProjectFeaturePack = true;
        _editingFeaturePackId = option.Pack.IsBuiltIn ? null : option.Pack.Id;
        _duplicatedFeaturePackId = option.Pack.IsBuiltIn ? option.Pack.Id : null;
        ProjectProfileName = option.Name + (option.Pack.IsBuiltIn ? " (copie)" : string.Empty);
        ProjectProfileDescription = option.Description;
        PopulateProjectProfilePlugins(option.Pack.EnabledPlugins, option.Pack.DisabledPlugins);
        foreach (var setting in option.Pack.IniSettings)
            ProjectProfileIniSettings.Add(new(setting, RemoveProjectProfileIniSetting));
        OnPropertyChanged(nameof(CanDeleteSelectedProjectProfile));
    }

    private async Task SaveProjectFeaturePackAsync()
    {
        if (string.IsNullOrWhiteSpace(ProjectProfileName) || ProjectProfileName.Length > 100 || ProjectProfileDescription.Length > 500)
            throw new InvalidOperationException("Indiquez un nom de 1 à 100 caractères et une description de 500 caractères maximum.");
        var settings = ProjectProfileIniSettings.Select(item => item.ToModel()).ToArray();
        if (settings.Length > 5000) throw new InvalidOperationException("Maximum 5 000 réglages INI.");
        foreach (var setting in settings) UnrealProjectIni.ValidateSetting(setting);
        var pack = new ProjectFeaturePack(_editingFeaturePackId ?? CreateProjectProfileId(ProjectProfileName),
            ProjectProfileName.Trim(), ProjectProfileDescription.Trim(),
            ProjectProfilePlugins.Where(item => item.State == true).Select(item => item.Name).ToArray(),
            ProjectProfilePlugins.Where(item => item.State == false).Select(item => item.Name).ToArray(),
            settings) { IsBuiltIn = false };
        _customProjectFeaturePacks.RemoveAll(item => item.Id.Equals(pack.Id, StringComparison.OrdinalIgnoreCase));
        _customProjectFeaturePacks.Add(pack);
        await _settings.SetAsync(ProjectFeaturePacksSetting, JsonSerializer.Serialize(_customProjectFeaturePacks)).ConfigureAwait(true);
        RebuildProjectFeaturePacks(pack.Id);
        _duplicatedFeaturePackId = null;
        IsProjectProfileEditorVisible = false;
        StatusMessage = $"Pack « {pack.DisplayName} » enregistré et appliqué.";
    }

    private async Task DeleteProjectFeaturePackAsync()
    {
        if (_editingFeaturePackId is null) return;
        _customProjectFeaturePacks.RemoveAll(item => item.Id.Equals(_editingFeaturePackId, StringComparison.OrdinalIgnoreCase));
        await _settings.SetAsync(ProjectFeaturePacksSetting, JsonSerializer.Serialize(_customProjectFeaturePacks)).ConfigureAwait(true);
        RebuildProjectFeaturePacks();
        IsProjectProfileEditorVisible = false;
        StatusMessage = "Pack personnalisé supprimé ; les modèles intégrés sont conservés.";
    }
}
