using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Windows.Input;
using CyEngineHub.Desktop.ViewModels;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed unsafe partial class ImGuiWorkspace
{
    internal Dictionary<string, Vector4> Elements { get; } = new(StringComparer.Ordinal);
    private string _resourceQuery = "";
    private object? _selectedResource;
    private string? _resourceEngineSort;
    private UiNode[] _previousModals = [];
    private bool _focusCompilation;
    internal void FocusCompilation() => _focusCompilation = true;
    internal void Record(string key)
    {
        var min = Gui.GetItemRectMin(); var max = Gui.GetItemRectMax();
        if (Gui.IsItemVisible()) Elements[key] = new(min.X, min.Y, max.X, max.Y);
    }
    private static string Value(object? model, string property) => Text(model, "{Binding " + property + "}");
    private static bool Flag(object? model, string property) => UiBinding.Boolean(model, "{Binding " + property + "}", false);
    private static void MutedText(string text)
    {
        Gui.PushStyleColor(ImGuiCol.Text, ImGuiTheme.Muted); Gui.TextUnformatted(text); Gui.PopStyleColor();
    }
    private static void TextTooltip(string text) { Gui.BeginTooltip(); Gui.TextUnformatted(text); Gui.EndTooltip(); }
    private void ActionButton(object? model, string label, string command, bool primary = false, float width = 0, CyUiVariant? variant = null)
    {
        var action = UiBinding.Read(model, "{Binding " + command + "}") as ICommand;
        Gui.PushID(command);
        var enabled = action?.CanExecute(null) == true;
        Gui.BeginDisabled(!enabled);
        if (CyUiNative.Button(label, enabled ? variant ?? ImGuiTheme.ActionVariant(command, primary) : CyUiVariant.Secondary, new(width, 0)))
        {
            Execute(model, "{Binding " + command + "}");
        }
        Record("action/" + command);
        if (command is "ToggleProjectCreatorCommand" or "ToggleEngineImporterCommand") Record("creation-action/" + command);
        Gui.EndDisabled(); Gui.PopID();
    }
    private void StudioNav(string label, string command, string active)
    {
        if (Gui.Selectable(label, Flag(_root, active), ImGuiSelectableFlags.None, new(0, 29 * UiScale)))
        {
            _resourceQuery = ""; _selectedResource = null;
            Execute(_root, "{Binding " + command + "}");
        }
        Record("nav/" + label);
    }
    private void DrawStudioShell(Vector2 size)
    {
        // Fixed chrome, independent scroll regions, no scrolling the entire app.
        Gui.BeginChild("studio-body", new(0, -27 * UiScale), ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollbar);
        Gui.BeginChild("studio-sidebar", new(180 * UiScale, 0), ImGuiChildFlags.Borders, ImGuiWindowFlags.NoScrollbar);
        var logsVisible = Flag(_root, "IsLogsNavigationVisible");
        var footerHeight = (logsVisible ? 6 : 5) * (29 * UiScale + Gui.GetStyle().ItemSpacing.Y) + 20 * UiScale +
            Gui.GetTextLineHeightWithSpacing() + Gui.GetStyle().ItemSpacing.Y + 1;
        Gui.BeginChild("sidebar-main", new(0, -footerHeight), ImGuiChildFlags.None);
        if (_logo is not null) { Gui.Image(new ImTextureRef { TexID = new ImTextureID((ulong)_image(_logo)) }, new(28)); Gui.SameLine(); }
        Gui.BeginGroup(); Gui.TextUnformatted("CYENGINEHUB"); Gui.TextColored(ImGuiTheme.AccentLabel, "STUDIO  /  V2"); Gui.EndGroup();
        Gui.TextDisabled(Value(_root, "ApplicationVersion"));
        if (_root is MainWindowViewModel updates)
        {
            if (updates.IsUpdateCheckActive)
            { Gui.TextWrapped("Recherche de mise à jour…"); Record("updates/checking"); }
            else if (updates.IsUpdateDownloadActive)
            { Gui.TextWrapped("Mise à jour en téléchargement…"); Record("updates/downloading"); }
            else if (updates.AvailableUpdate is not null)
            {
                ActionButton(updates, "Mise à jour disponible", "ShowAvailableUpdateCommand", true);
                Record("updates/available");
            }
            else if (updates.IsUpdateCheckFailed)
            {
                ActionButton(updates, "Réessayer la mise à jour", "CheckForUpdatesCommand");
                Record("updates/retry");
            }
            else if (updates.HasCheckedForUpdates)
            { Gui.TextDisabled("CyEngineHub est à jour"); Record("updates/current"); }
            if ((updates.IsUpdateCheckActive || updates.AvailableUpdate is not null || updates.IsUpdateCheckFailed || updates.HasCheckedForUpdates) && Gui.IsItemHovered())
                Gui.SetTooltip(updates.UpdateStatus);
        }
        Gui.Spacing(); Gui.Separator(); Gui.Spacing();
        Gui.TextDisabled("ESPACE DE TRAVAIL");
        StudioNav("Moteurs", "ShowEnginesCommand", "IsEnginesNavigationActive");
        StudioNav("Projets", "ShowProjectsCommand", "IsProjectsNavigationActive");
        StudioNav("Bibliothèque", "ShowLibraryCommand", "IsLibraryNavigationActive");
        StudioNav("Extensions", "ShowHubExtensionsCommand", "IsExtensionsNavigationActive");
        StudioNav("Outils", "ShowToolchainsCommand", "IsToolsNavigationActive");
        Gui.EndChild();
        Gui.Separator();
        Gui.TextDisabled("ACTIVITÉ");
        Record("nav/activity-heading");
        StudioNav("Stockage", "ShowStorageCommand", "IsStorageNavigationActive");
        if (_root is MainWindowViewModel activity)
        {
            StudioActivityNav(activity, false);
            StudioActivityNav(activity, true);
        }
        if (logsVisible) StudioNav("Journal", "ShowLogsCommand", "IsLogsNavigationActive");
        StudioNav("Paramètres", "ShowSettingsCommand", "IsSettingsNavigationActive");
        if (Gui.Selectable(_root is MainWindowViewModel { DocumentationLanguage: "fr" } ? "Aide / Documentation" : "Help / Documentation", false, ImGuiSelectableFlags.None, new(0, 29 * UiScale)))
            Execute(_root, "{Binding ShowDocumentationCommand}");
        Record("help/open");
        Gui.EndChild(); Gui.SameLine();
        Gui.BeginChild("studio-workspace", new(0, 0), ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollbar);
        if (!Flag(_root, "IsEngineDetailsVisible") && !Flag(_root, "IsProjectDetailsVisible") &&
            _root is MainWindowViewModel navigation && navigation.NavigateBackCommand.CanExecute(null))
        {
            ActionButton(navigation, navigation.NavigationBackLabel, "NavigateBackCommand"); Gui.SameLine();
        }
        if (Flag(_root, "IsEngineDetailsVisible") || Flag(_root, "IsProjectDetailsVisible"))
        {
            var engine = Flag(_root, "IsEngineDetailsVisible");
            ActionButton(_root, engine ? "< Moteurs" : "< Projets", engine ? "ShowEnginesCommand" : "ShowProjectsCommand"); Gui.SameLine();
        }
        Gui.TextUnformatted(Value(_root, "HeaderTitle")); Record("header/title"); Gui.SameLine();
        ActionButton(_root, "?  F1", "ShowContextualDocumentationCommand");
        if (Gui.IsItemHovered()) Gui.SetTooltip("Open help for this screen / Aide de cet écran");
        var right = Gui.GetCursorScreenPos().X + Gui.GetContentRegionAvail().X;
        var helpEnd = Gui.GetItemRectMax().X;
        var badges = ConnectionSettingsProviders.Where(provider => Flag(_root, "Is" + provider + "ConnectionEnabled")).Select(provider =>
        {
            var connected = provider is "Epic" or "Fab" ? Flag(_root, "IsDirectFabConnected") : provider == "Quixel" && Flag(_root, "IsQuixelConnected");
            var label = (provider == "Quixel" ? "MEGASCANS" : provider.ToUpperInvariant()) + (connected ? " · Connecté" : provider == "Git" ? " · Non vérifié" : " · À connecter");
            return (Provider: provider, Connected: connected, Label: label);
        }).ToArray();
        // Reserve the entire left group, including the back button and contextual help.
        var spacing = Gui.GetStyle().ItemSpacing.X;
        var badgeWidth = badges.Sum(badge => ButtonWidth(badge.Label) + spacing);
        if (badges.Length > 0 && helpEnd + badgeWidth <= right)
            Gui.SameLine(right - Gui.GetWindowPos().X - badgeWidth + spacing);
        var firstBadge = true;
        foreach (var (provider, connected, label) in badges)
        {
            if (!firstBadge && Gui.GetItemRectMax().X + spacing + ButtonWidth(label) <= right) Gui.SameLine();
            firstBadge = false;
            ActionButton(_root, label, "Show" + provider + "ConnectionSettingsCommand", variant: connected ? CyUiVariant.Success : CyUiVariant.Secondary);
            Record("connection/" + provider + (connected ? "/connected" : "/disconnected"));
            if (Gui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Gui.SetTooltip(Value(_root, provider == "Unity" ? "UnityStoreConnectionStatus" : provider + "ConnectionStatus"));
        }
        Gui.Separator();
        Gui.BeginChild("studio-page", new(0, 0), ImGuiChildFlags.None);
        var page = _document.Pages.FirstOrDefault(node => Visible(node, _root));
        if (page is not null)
        {
            if (_page != page.Id) { _page = page.Id; _error = null; Gui.SetScrollY(0); }
            if (!DrawStudioPage(page)) DrawNode(page, _root);
        }
        Gui.EndChild(); Gui.EndChild(); Gui.EndChild();
        DrawEngineSelectionMenus();
        if (_root is MainWindowViewModel itemActions) { DrawItemContextMenus(itemActions); DrawPackGroups(itemActions); }
        Gui.Separator();
        Gui.TextColored(_error is null ? ImGuiTheme.Muted : ImGuiTheme.Rgb(0xE58C83),
            Elide(_error ?? Value(_root, "StatusMessage"), Math.Max(20, size.X - 35)));
    }
    private bool DrawStudioPage(UiNode page)
    {
        if (_root is not MainWindowViewModel vm) return false;
        if (vm.IsEnginesVisible || vm.IsProjectsVisible)
        {
            DrawResources(vm, vm.IsEnginesVisible);
            return true;
        }
        if (vm.IsStorageVisible) { DrawStorage(vm, page); return true; }
        if (vm.IsTasksVisible || vm.IsActionsVisible) { DrawTasks(vm); return true; }
        if (vm.IsEngineDetailsVisible) { DrawEngineDetails(vm, page); return true; }
        if (vm.IsToolchainsVisible) { DrawTools(vm, page); return true; }
        if (vm.IsHubExtensionsVisible) { DrawExtensions(vm, page); return true; }
        if (vm.IsPluginsVisible) { DrawPlugins(vm, page); return true; }
        if (vm.IsLibraryVisible || vm.IsSettingsVisible) { DrawSection(vm, page, vm.IsSettingsVisible); return true; }
        // The advanced forms use the same ImGui controls and command pipeline.
        return false;
    }
    private static void Metric(string name, string value)
    {
        Gui.TableNextColumn();
        Gui.BeginChild(name, new(0, 62), ImGuiChildFlags.Borders);
        Gui.TextDisabled(name); Gui.TextUnformatted(value); Gui.EndChild();
    }
    private void DrawResources(MainWindowViewModel vm, bool engines)
    {
        if (engines && _resourceEngineSort != vm.SelectedEngineSort)
        {
            _tableSorts.Remove("resources/engines");
            _resourceEngineSort = vm.SelectedEngineSort;
        }
        var familyProperty = engines ? "SelectedEngineTab" : "SelectedProjectTab";
        var tabs = vm.EngineTabs;
        foreach (var family in tabs)
        {
            var selected = Equals(UiBinding.Read(vm, "{Binding " + familyProperty + "}"), family);
            if (ToggleButton(family.Label, selected)) { Set(vm, "{Binding " + familyProperty + "}", family); _selectedResource = null; }
            Record("family/" + family.Label);
            Gui.SameLine();
        }
        Gui.NewLine();
        Gui.SetNextItemWidth(-1);
        Gui.InputTextWithHint("###resource-search", "Rechercher par nom, version ou chemin…", ref _resourceQuery, 4096);
        Record("resource-search");
        var actionFirst = true;
        var actionRight = Gui.GetCursorScreenPos().X + Gui.GetContentRegionAvail().X;
        if (engines)
        {
            ToolbarItem(ref actionFirst, actionRight, 145 * UiScale);
            Gui.SetNextItemWidth(145 * UiScale);
            if (Gui.BeginCombo("###engine-sort", vm.SelectedEngineSort))
            {
                foreach (var sort in vm.EngineSortOptions)
                    if (Gui.Selectable(sort, sort == vm.SelectedEngineSort)) Set(vm, "{Binding SelectedEngineSort}", sort);
                Gui.EndCombo();
            }
        }
        ToolbarItem(ref actionFirst, actionRight, ButtonWidth(engines ? "+ Ajouter un moteur" : "+ Nouveau projet"));
        ActionButton(vm, engines ? "+ Ajouter un moteur" : "+ Nouveau projet", engines ? "ToggleEngineImporterCommand" : "ToggleProjectCreatorCommand", true);
        var secondaryLabel = engines ? "Vérifier les mises à jour" : "Importer des projets…";
        ToolbarItem(ref actionFirst, actionRight, ButtonWidth(secondaryLabel));
        ActionButton(vm, secondaryLabel, engines ? "CheckOfficialEngineUpdatesCommand" : "ToggleManualProjectAddCommand");
        ToolbarItem(ref actionFirst, actionRight, ButtonWidth("Analyser les tailles"));
        DrawSizeAnalysisMenu(vm, engines ? "engines" : "projects");
        if (engines)
        {
            Gui.TextWrapped(vm.OfficialEngineUpdateSummary + "     |     " + vm.GitEngineUpdateSummary);
            Record("engine-update-summary");
        }
        IEnumerable<object> values = engines
            ? vm.VisibleEpicEngineDownloads.Cast<object>().Concat(vm.VisibleEngines).Concat(vm.VisibleLocalEngineInstallations)
            : vm.VisibleProjects.Cast<object>().Concat(vm.VisibleLocalEngineProjects);
        var items = values.Where(item => (!vm.FavoritesOnly || vm.IsResourceFavorite(item)) && (string.IsNullOrWhiteSpace(_resourceQuery) ||
            (ResourceName(item) + " " + ResourceVersion(item) + " " + Value(item, "Path"))
            .Contains(_resourceQuery.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();
        if (vm.FavoritesFirst) items = items.OrderByDescending(vm.IsResourceFavorite).ToArray();
        if (!engines) SynchronizeItemSelection("projects", items);
        var cards = engines ? vm.EngineCardsView : vm.ProjectCardsView;
        var minimal = engines ? vm.EngineImageOnlyCards : vm.ProjectImageOnlyCards;
        var rowImages = engines ? vm.EngineRowImages : vm.ProjectRowImages;
        var mode = cards ? minimal ? 1 : 0 : rowImages ? 3 : 2;
        if (engines)
        {
            var availablePaths = values.Select(item => Value(item, "Path")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _selectedEnginePaths.IntersectWith(availablePaths);
        }
        DrawResourceDisplayToolbar(vm, engines, mode, items.Length);
        if (_selectedResource is not null && !items.Contains(_selectedResource)) _selectedResource = null;
        if (cards && minimal) DrawMinimalResourceCards(items, engines);
        else if (cards) DrawResourceCards(items, engines);
        else DrawResourceTable(items, engines, "resources", Math.Max(180, Gui.GetContentRegionAvail().Y - 12), rowImages);
        Record("resources/full-width");
    }
    private static string ResourceName(object item) => Value(item, item is EngineCardViewModel ? "DisplayName" : "Name");
    private static string ResourceVersion(object item) => Value(item, item is EngineCardViewModel ? "VersionLabel" : item is ProjectCardViewModel ? "EngineLabel" : "Version");
    private static string ResourceType(object item) => item is ProjectCardViewModel project
        ? project.ModuleCount > 0 ? "C++" : "Blueprint"
        : Value(item, "Family");
    private void DrawResourceTable(object[] items, bool engines, string id, float height, bool images = false)
    {
        id += engines ? "/engines" : "/projects";
        if (!Gui.BeginTable(id, 5, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable |
            ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp, new System.Numerics.Vector2(0, height))) return;
        Gui.TableSetupColumn(engines ? "Moteur" : "Projet", ImGuiTableColumnFlags.WidthStretch, 2);
        Gui.TableSetupColumn("Version", ImGuiTableColumnFlags.WidthFixed, 85);
        Gui.TableSetupColumn("Emplacement", ImGuiTableColumnFlags.WidthStretch, 3);
        Gui.TableSetupColumn(engines ? "Taille" : "Type", ImGuiTableColumnFlags.WidthFixed, 105);
        if (engines) Gui.TableSetupColumn("État / mise à jour", ImGuiTableColumnFlags.WidthFixed, 165 * UiScale);
        else Gui.TableSetupColumn("Taille", ImGuiTableColumnFlags.WidthFixed, 120 * UiScale);
        Gui.TableSetupScrollFreeze(0, 1);
        SortableHeaders(id, engines ? ["Moteur", "Version", "Emplacement", "Taille", "État / mise à jour"] : ["Projet", "Version", "Emplacement", "Type", "Taille"]);
        items = SortTableItems(id, items, (item, column) => column switch
        { 0 => ResourceName(item), 1 => ResourceVersion(item), 2 => Value(item, "Path"), 4 => engines ? item is EngineCardViewModel { IsOfficialEpic: false, HasGitCheck: true } git ? git.GitUpdateLabel : Value(item, "OfficialUpdateLabel") : (_root as MainWindowViewModel)?.ResourceSizeBytes(item), _ => engines ? SizeSortValue(Value(item, "EffectiveSizeLabel")) : ResourceType(item) });
        if (_root is MainWindowViewModel favoriteVm && favoriteVm.FavoritesFirst) items = items.OrderByDescending(favoriteVm.IsResourceFavorite).ToArray();
        if (!engines) SynchronizeItemSelection("projects", items);
        var rowHeight = Math.Max((items.Any(item => item is EngineDownloadCardViewModel) ? 62 : images ? 50 : 30) * UiScale, Gui.GetFrameHeight() + Gui.GetStyle().CellPadding.Y * 2);
        Clipped(items.Length, rowHeight, index =>
        {
            var item = items[index]; Gui.PushID(index); Gui.TableNextRow(ImGuiTableRowFlags.None, rowHeight);
            if (engines && Flag(item, "IsOfficialEpic") && Flag(item, "IsInstallationAvailable")) Gui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, Gui.ColorConvertFloat4ToU32(ImGuiTheme.OfficialRow));
            Gui.TableNextColumn();
            if (engines && Flag(item, "IsOfficialEpic")) Gui.PushStyleColor(ImGuiCol.Text, ImGuiTheme.Success);
            var rowLabel = ResourceName(item) + (engines && Flag(item, "IsOfficialEpic") ? " · officiel" : "");
            var favoriteRow = _root is MainWindowViewModel rowVm && rowVm.IsResourceFavorite(item);
            if (favoriteRow) rowLabel = "     " + rowLabel;
            var nameWidth = Gui.GetContentRegionAvail().X;
            PushRowSelection();
            if (Gui.Selectable((images ? "" : rowLabel) + "###item", IsResourceSelected(item, engines),
                ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowDoubleClick | (item is EngineDownloadCardViewModel ? ImGuiSelectableFlags.AllowOverlap : ImGuiSelectableFlags.None), new(0, rowHeight - Gui.GetStyle().CellPadding.Y * 2)))
            {
                SelectResource(item, items, engines);
            }
            // Keep activation separate from Selectable's press policy: selected,
            // spanning rows can consume the press while still owning the double click.
            if (Gui.IsItemHovered() && Gui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
            { SelectResource(item, items, engines); Execute(item, "{Binding OpenDetailsCommand}"); }
            Record("row/" + ResourceName(item));
            if (IsResourceSelected(item, engines)) Record("selection/row/" + ResourceName(item));
            if (!engines && Gui.IsItemClicked(ImGuiMouseButton.Right)) { _selectedResource = item; RequestItemContext(item); }
            Gui.PopStyleColor(3);
            if (item is EngineDownloadCardViewModel rowDownload) Record("engine-download/row/" + rowDownload.TaskId);
            RecordEngineSelection(item, engines);
            if (engines && Gui.IsItemClicked(ImGuiMouseButton.Right)) RequestEngineContext(item);
            if (images) DrawResourceRowImage(item, rowLabel, nameWidth, rowHeight);
            if (favoriteRow) DrawFavoriteMarker(Gui.GetItemRectMin() + new Vector2(9, 10) * UiScale);
            if (engines && Flag(item, "IsOfficialEpic")) { Record("official-engine/" + Value(item, "Path")); Gui.PopStyleColor(); }
            Gui.TableNextColumn(); Gui.TextUnformatted(ResourceVersion(item));
            Gui.TableNextColumn(); Gui.TextUnformatted(Elide(Value(item, "Path"), Gui.GetContentRegionAvail().X));
            if (Gui.IsItemHovered()) Gui.SetTooltip(Value(item, "Path"));
            if (item is EngineDownloadCardViewModel downloading && Gui.IsItemHovered()) TextTooltip(downloading.Message);
            Gui.TableNextColumn();
            if (item is EngineDownloadCardViewModel download)
            {
                OperationProgress((float)download.ProgressPercent / 100, new(-1, 7), download.StatusLabel);
                MutedText(download.ProgressPercent.ToString("0.#", CultureInfo.CurrentCulture) + " %");
            }
            else Gui.TextDisabled(engines ? Value(item, "EffectiveSizeLabel") : ResourceType(item));
            if (engines)
            {
                Gui.TableNextColumn();
                if (item is EngineCardViewModel { IsOfficialEpic: false, HasGitCheck: true, IsInstallationAvailable: true } source)
                    DrawGitRevision(source);
                else Gui.TextColored(item is EngineDownloadCardViewModel || !Flag(item, "IsInstallationAvailable") && item is EngineCardViewModel || Flag(item, "OfficialUpdateAvailable") ? ImGuiTheme.Warning : ImGuiTheme.Muted, Elide(Value(item, "OfficialUpdateLabel"), Gui.GetContentRegionAvail().X));
                if (item is EngineDownloadCardViewModel pending)
                {
                    if (pending.CanCancel) { ActionButton(pending, pending.IsCancellationRequested ? "Annulation…" : "Annuler", "CancelCommand"); Record("engine-download/cancel/" + pending.TaskId); }
                    if (pending.CanRetry) { ActionButton(pending, "Reprendre", "RetryCommand", true); Record("engine-download/retry/" + pending.TaskId); }
                    if (Gui.IsItemHovered()) TextTooltip(pending.Message);
                }
            }
            if (!engines) { Gui.TableNextColumn(); Gui.TextDisabled((_root as MainWindowViewModel)?.ResourceSizeLabel(item) ?? "À analyser"); }
            Gui.PopID();
        });
        if (items.Length == 0) { Gui.TableNextRow(); Gui.TableNextColumn(); Gui.TextDisabled("Aucun élément. Ajoutez un dossier ou actualisez la détection."); }
        Gui.EndTable();
    }
    private static unsafe void Clipped(int count, float height, Action<int> draw)
    {
        var clipper = new ImGuiListClipperPtr(Gui.ImGuiListClipper());
        try { clipper.Begin(count, height); while (clipper.Step()) for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++) draw(i); }
        finally { clipper.Destroy(); }
    }
    private void DrawStorage(MainWindowViewModel vm, UiNode page)
    {
        var labels = new[] { "Vue d’ensemble", "Moteurs", "Projets", "Packs", "Caches / nettoyage" };
        for (var i = 0; i < labels.Length; i++)
        {
            if (i != 0) Gui.SameLine();
            var index = i;
            if (ToggleButton(labels[i], vm.StorageOverviewTab == index)) Set(vm, "{Binding StorageOverviewTab}", index);
            Record("storage-tab/" + labels[i]);
        }
        Gui.Separator();
        Gui.TextDisabled(vm.StorageMeasurementDate);
        ActionButton(vm, "Analyser le stockage", "RefreshStorageCommand", true); Gui.SameLine();
        Gui.TextDisabled(vm.StorageStatusSummary);
        if (Gui.BeginTable("storage-metrics", 4, ImGuiTableFlags.SizingStretchSame))
        {
            Metric("MOTEURS", vm.StorageEngineSize); Metric("PROJETS", vm.StorageProjectSize);
            Metric("PACKS", vm.StoragePacksSize); Metric("RÉCUPÉRABLE", vm.StorageReclaimableSize); Gui.EndTable();
        }
        foreach (var drive in vm.StorageDrives)
        {
            Gui.TextUnformatted(drive.Name + "  ·  " + drive.Free + " libres / " + drive.Total);
            Gui.ProgressBar((float)drive.UsedPercent / 100, new(-1, 5), "");
            if (drive.Drive.IsLowSpace) Gui.TextColored(ImGuiTheme.Rgb(0xF0A43A), "Espace faible : vérifiez vos prochains téléchargements.");
        }
        if (!string.IsNullOrWhiteSpace(vm.StorageAnalysisWarnings)) Gui.TextWrapped(vm.StorageAnalysisWarnings);
        if (Gui.CollapsingHeader("Quotas et ordre des bibliothèques"))
            foreach (var location in vm.StorageLibraryCapacities)
            { Gui.TextUnformatted(location.Name + " · " + location.Quota); Gui.TextDisabled(location.Path); Gui.TextWrapped(location.Status); }
        if (vm.HasPendingStorageCleanup)
        {
            Gui.TextWrapped(vm.PendingStorageCleanupSummary);
            ActionButton(vm, "Confirmer le nettoyage", "ConfirmStorageCleanupCommand"); Gui.SameLine();
            ActionButton(vm, "Annuler", "CancelStorageCleanupCommand");
        }
        if (Gui.BeginTable("storage-entries", 4, ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable,
            new System.Numerics.Vector2(0, Math.Max(120, Gui.GetContentRegionAvail().Y - 12))))
        {
            foreach (var label in new[] { "Propriétaire / type", "Taille", "Chemin", "Actions" }) Gui.TableSetupColumn(label);
            Gui.TableSetupScrollFreeze(0, 1); SortableHeaders("storage-entries", ["Propriétaire / type", "Taille", "Chemin", "Actions"], 3);
            foreach (var entry in SortTableItems("storage-entries", vm.FilteredStorageEntries.ToArray(),
                (entry, column) => column switch { 0 => entry.Owner, 1 => entry.Entry.SizeBytes, _ => (object)entry.Path }))
            {
                Gui.PushID(entry.Entry.Id); Gui.TableNextRow(); Gui.TableNextColumn();
                Gui.TextUnformatted(entry.Owner); Gui.TextDisabled(entry.Category);
                Gui.TableNextColumn(); Gui.TextUnformatted(entry.Size);
                Gui.TableNextColumn(); Gui.TextUnformatted(Elide(entry.Path, Gui.GetContentRegionAvail().X));
                if (Gui.IsItemHovered()) Gui.SetTooltip(entry.Path);
                Gui.TableNextColumn(); ActionButton(entry, "Dossier", "OpenFolderCommand");
                if (entry.CanClean) ActionButton(entry, "Préparer le nettoyage", "PrepareCleanupCommand");
                Gui.PopID();
            }
            Gui.EndTable();
        }
    }
    private void DrawTasks(MainWindowViewModel vm)
    {
        var actions = vm.IsActionsVisible;
        var items = vm.VisibleActivityTasks.ToArray();
        Gui.TextDisabled(actions ? "ACTIONS · INSTALLATIONS / COMPILATIONS / ANALYSES" : "TÉLÉCHARGEMENTS");
        var right = Gui.GetCursorScreenPos().X + Gui.GetContentRegionAvail().X;
        if (!actions) ActionButton(vm, "Paramètres de téléchargement", "ShowDownloadSettingsCommand");
        var options = $"{vm.DownloadConcurrency} transferts simultanés · {vm.EngineChunkConcurrency} connexions / moteur · {vm.FabDownloadConnections} / Fab · {vm.QuixelDownloadConnections} / Megascans";
        if (!actions)
        {
            if (Gui.GetItemRectMax().X + Gui.GetStyle().ItemSpacing.X + Gui.CalcTextSize(options).X <= right) Gui.SameLine();
            Gui.TextDisabled(options);
            Gui.TextDisabled("Après le transfert, suivez la préparation et l’installation des moteurs dans Actions.");
        }
        Gui.TextUnformatted($"{items.Length} opération(s) · {(actions ? vm.RunningActions : vm.RunningDownloads)} en cours · {(actions ? vm.QueuedActions : vm.QueuedDownloads)} en attente · {(actions ? vm.FailedActions : vm.FailedDownloads)} en échec");
        if (!Gui.BeginTable("task-table-v2", 5, ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable,
            new System.Numerics.Vector2(0, Math.Max(100, Gui.GetContentRegionAvail().Y - 10)))) return;
        Gui.TableSetupColumn("Opération", ImGuiTableColumnFlags.WidthStretch, 4);
        Gui.TableSetupColumn("État", ImGuiTableColumnFlags.WidthFixed, 105 * UiScale);
        Gui.TableSetupColumn("Progression", ImGuiTableColumnFlags.WidthStretch, 1);
        Gui.TableSetupColumn("Durée", ImGuiTableColumnFlags.WidthFixed, 78 * UiScale);
        Gui.TableSetupColumn("Actions", ImGuiTableColumnFlags.WidthFixed, 168 * UiScale);
        Gui.TableSetupScrollFreeze(0, 1); SortableHeaders("task-table", ["Opération", "État", "Progression", "Durée", "Actions"], 4);
        foreach (var task in SortTableItems("task-table", items,
            (task, column) => column switch { 0 => task.Title, 1 => task.Status, 2 => task.ProgressPercent, _ => (object)task.DurationSeconds }))
        {
            var messages = task.Message.Replace(" · Vitesse :", "\nVitesse :", StringComparison.Ordinal).Split('\n');
            var resumable = vm.EpicEngineDownloads.FirstOrDefault(item => item.TaskId == task.Id && item.CanRetry);
            var buttonCount = task.Links.Count + (task.CanCancel || task.RetryCommand is not null || resumable is not null ? 1 : 0);
            var rowHeight = Math.Max((messages.Length + 1) * Gui.GetTextLineHeightWithSpacing(),
                buttonCount * (Gui.GetFrameHeight() + Gui.GetStyle().ItemSpacing.Y));
            Gui.PushID(task.Id.ToString()); Gui.TableNextRow(ImGuiTableRowFlags.None, rowHeight); Gui.TableNextColumn();
            var origin = Gui.GetCursorScreenPos();
            var clicked = Gui.Selectable("###task", false, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowDoubleClick | ImGuiSelectableFlags.AllowOverlap, new(0, rowHeight));
            var openTarget = clicked && Gui.IsMouseDoubleClicked(ImGuiMouseButton.Left);
            Record("task/" + task.Id);
            Gui.SetCursorScreenPos(origin);
            Gui.TextUnformatted(Elide(task.Title, Gui.GetContentRegionAvail().X));
            if (task.IsFailed || task.IsQueued || task.IsRunning)
            {
                Gui.PushStyleColor(ImGuiCol.Text, task.IsFailed && !task.IsSuperseded ? ImGuiTheme.Error : ImGuiTheme.Muted);
                Gui.PushTextWrapPos(0);
                Gui.TextUnformatted(task.IsRunning ? string.Join("\n", messages) : task.Message);
                Gui.PopTextWrapPos();
                Gui.PopStyleColor();
                if (task.IsFailed) Record("task/error/" + task.Id);
                if (task.IsFailed && Gui.BeginPopupContextItem("error"))
                {
                    if (Gui.MenuItem("Copier l’erreur")) Gui.SetClipboardText(task.Message);
                    Gui.EndPopup();
                }
            }
            else
            {
                foreach (var line in messages) MutedText(Elide(line, Gui.GetContentRegionAvail().X));
                if (Gui.IsItemHovered()) TextTooltip(task.Message);
            }
            Gui.TableNextColumn();
            if (task.IsFailed) Gui.TextColored(task.IsSuperseded ? ImGuiTheme.Muted : ImGuiTheme.Error, task.IsSuperseded ? "Échec · relancé" : task.Status);
            else Gui.TextUnformatted(task.Status);
            Gui.TextDisabled(Elide(task.Category, Gui.GetContentRegionAvail().X));
            Gui.TableNextColumn();
            if (task.IsQueued) MutedText("—");
            else
            {
                OperationProgress((float)task.ProgressPercent / 100, new(-1, 5), task.Status, task.IsProgressIndeterminate, task.Id.ToString());
                MutedText(task.ProgressLabel);
            }
            Gui.TableNextColumn(); Gui.TextUnformatted(task.IsQueued ? "—" : task.Duration);
            Gui.TableNextColumn();
            var actionsX = Gui.GetCursorScreenPos().X;
            if (task.CanCancel) { ActionButton(task, "Annuler", "CancelCommand"); Record("task/cancel/" + task.Id); }
            if (task.RetryCommand is not null) { ActionButton(task, "Reprendre", "RetryCommand", true); Record("task/retry/" + task.Id); }
            else if (resumable is not null) { ActionButton(resumable, "Reprendre", "RetryCommand", true); Record("task/retry/" + task.Id); }
            var linkIndex = 0;
            foreach (var link in task.Links) { Gui.PushID(linkIndex++); ActionButton(link, link.Label, "OpenCommand"); Gui.PopID(); }
            if (openTarget && Gui.GetMousePos().X < actionsX) Execute(task, "{Binding OpenTargetCommand}");
            Gui.PopID();
        }
        if (items.Length == 0) { Gui.TableNextRow(); Gui.TableNextColumn(); Gui.TextDisabled("Aucune opération dans cette file pour le moment."); }
        Gui.EndTable();
    }
}
