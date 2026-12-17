using System.Text.Json;
using Avalonia.Controls;
using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Projects.Creation;

static partial class Program
{
    static async Task TestProjectCreationForm(Window window, MainWindowViewModel vm)
    {
        vm.ShowProjectsCommand.Execute(null); vm.ToggleProjectCreatorCommand.Execute(null);
        vm.NewProjectParentDirectory = Output; vm.NewProjectName = "BlueprintFixture";
        await ImGuiDiagnostics.FramesAsync(window, 5);
        Check(ImGuiDiagnostics.Elements(window).Contains("combo/SelectedProjectCreationFamily") &&
            ImGuiDiagnostics.Elements(window).Contains("combo/SelectedProjectCreationCodeKind"), "Environment and Blueprint/C++ choices are separate, permanently visible controls");
        Check(!ImGuiDiagnostics.Elements(window).Contains("field/NewProjectEngineAssociation"), "Unreal association is not an unexplained editable field");
        Check(ImGuiDiagnostics.Elements(window).Any(key => key.StartsWith("command/BrowseNewProjectParentDirectory/", StringComparison.Ordinal)), "The parent folder has an explicit native Browse action");
        var engine = vm.SelectedProjectCreationEngine;
        var profile = vm.SelectedProjectCreationConfiguration;
        var overrides = (Dictionary<string, bool>)typeof(MainWindowViewModel).GetField("_manualProjectPlugins", Private)!.GetValue(vm)!;
        overrides["FixtureOverride"] = false;
        var iniDocument = vm.ProjectCreationIniDocuments.First();
        iniDocument.Content += "\n[Fixture]\nKeepManualSetting=True\n";
        var iniContent = iniDocument.Content;
        await ImGuiDiagnostics.ClickAsync(window, "combo/SelectedProjectCreationCodeKind");
        await ImGuiDiagnostics.ClickAsync(window, "combo-option/SelectedProjectCreationCodeKind/0");
        Check(vm.SelectedProjectCreationPreset?.Preset.IsCodeProject == false, "The real Blueprint control selects the Blueprint creation preset");
        Check(ReferenceEquals(engine, vm.SelectedProjectCreationEngine) && ReferenceEquals(profile, vm.SelectedProjectCreationConfiguration) && overrides.ContainsKey("FixtureOverride"),
            "Changing Blueprint/C++ keeps the selected engine, profile and manual plugin overrides");
        Check(vm.ProjectCreationIniDocuments.Contains(iniDocument) && iniDocument.Content == iniContent,
            "Changing Blueprint/C++ preserves hand-edited INI documents");
        var service = new ProjectCreationService();
        var blueprint = await service.CreateAsync(new(vm.SelectedProjectCreationPreset!.Preset, vm.NewProjectName, vm.NewProjectParentDirectory,
            vm.NewProjectEngineAssociation, [], vm.SelectedProjectCreationConfiguration?.Profile));
        using (var descriptor = JsonDocument.Parse(await File.ReadAllTextAsync(blueprint.ProjectMarker)))
        {
            Check(!Directory.Exists(Path.Combine(blueprint.ProjectRoot, "Source")) && descriptor.RootElement.GetProperty("Modules").GetArrayLength() == 0,
                "Blueprint choice creates an actual project with no C++ modules or Source directory");
        }
        Check(vm.ProjectCreationDestinationPreview.EndsWith(Path.Combine(Output, "BlueprintFixture"), StringComparison.Ordinal), "Destination preview includes the project subfolder, not only its parent");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-blueprint.png"));
        await ImGuiDiagnostics.ClickAsync(window, "combo/SelectedProjectCreationCodeKind");
        await ImGuiDiagnostics.ClickAsync(window, "combo-option/SelectedProjectCreationCodeKind/1");
        Check(vm.SelectedProjectCreationPreset?.Preset.IsCodeProject == true, "The real C++ control selects the code creation preset");
        vm.NewProjectName = "CppFixture";
        var cpp = await service.CreateAsync(new(vm.SelectedProjectCreationPreset!.Preset, vm.NewProjectName, vm.NewProjectParentDirectory,
            vm.NewProjectEngineAssociation, [], vm.SelectedProjectCreationConfiguration?.Profile));
        using (var descriptor = JsonDocument.Parse(await File.ReadAllTextAsync(cpp.ProjectMarker)))
        {
            Check(File.Exists(Path.Combine(cpp.ProjectRoot, "Source", "CppFixture", "CppFixture.Build.cs")) &&
                File.Exists(Path.Combine(cpp.ProjectRoot, "Source", "CppFixtureEditor.Target.cs")) && descriptor.RootElement.GetProperty("Modules").GetArrayLength() == 1,
                "C++ choice creates real runtime source, build rules and the Editor target");
        }
        vm.NewProjectName = "../Outside";
        Check(vm.ProjectCreationDestinationPreview.StartsWith("Nom invalide", StringComparison.Ordinal), "An invalid project name cannot produce a misleading destination preview");
        vm.NewProjectName = "CppFixture";
        await ImGuiDiagnostics.ClickAsync(window, "expander/ProjectCreationAdvanced");
        Check(!ImGuiDiagnostics.Elements(window).Contains("field/NewProjectEngineAssociation"), "Advanced Unreal association remains automatic and read-only");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-advanced.png"));
        foreach (var width in new[] { 1280, 960 })
        {
            window.Width = width; await ImGuiDiagnostics.FramesAsync(window, 4);
            var name = ImGuiDiagnostics.ElementBounds(window, "field/NewProjectName");
            var folder = ImGuiDiagnostics.ElementBounds(window, "field/NewProjectParentDirectory");
            Check(name.Z <= folder.X && Math.Abs(name.Y - folder.Y) < 2, "Labeled name and parent fields align without overlap at " + width);
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-form-" + width + ".png"));
        }
        vm.SelectedProjectCreationFamily = "Godot";
        Check(!vm.IsUnrealProjectCreation && vm.NewProjectEngineAssociation.Length == 0, "Switching to another environment does not carry an Unreal association into that project");
        vm.SelectedProjectCreationFamily = "Unreal Engine";
        Check(vm.IsUnrealProjectCreation && vm.NewProjectEngineAssociation == engine!.Association, "Returning to Unreal restores the selected engine association automatically");
        Check(vm.SelectedProjectCreationConfiguration?.Profile.Id == "unreal-standard",
            "Returning to Unreal selects Standard instead of the alphabetically first VR profile");
        await TestProjectCreationRepair(window, vm, engine!);
    }

    static async Task TestProjectCreationRepair(Window window, MainWindowViewModel vm, ProjectCreationEngineOptionViewModel current)
    {
        vm.SelectedProjectCreationCodeKind = "Blueprint uniquement";
        vm.NewProjectName = "LegacyBlueprint";
        vm.SelectedProjectCreationEngine = null;
        Check(!vm.CanCreateProjectConfiguration && vm.CreateProjectToolTip.Contains("Sélectionnez un moteur"),
            "The tooltip explains the missing engine");
        vm.UseEnginePluginDefaults = true;
        Check(!vm.CanCreateProjectConfiguration, "Engine defaults still require a selected installation");
        var legacy = new ProjectCreationEngineOptionViewModel(current.Engine with
        {
            Id = "fixture:legacy", AssociationId = "4.25", DisplayName = "Unreal Engine", Version = new(4, 25, 4),
            RootPath = Path.Combine(Output, "UE_4.25"),
        });
        vm.ProjectCreationEngines.Add(legacy);
        vm.SelectedProjectCreationEngine = legacy;
        await WaitFor(() => !vm.IsProjectCreationPluginLoading);
        Check(vm.CanCreateProjectConfiguration && !vm.HasProjectCreationAction, "Engine defaults do not require a plugin scan");
        vm.UseEnginePluginDefaults = false;
        Check(!vm.CanCreateProjectConfiguration && vm.ProjectCreationActionLabel == "Relancer l’analyse",
            "An empty inventory offers a rescan instead of silently omitting every plugin");
        var plugins = Directory.CreateDirectory(Path.Combine(legacy.Path, "Engine", "Plugins")).FullName;
        await File.WriteAllTextAsync(Path.Combine(plugins, "Fixture.uplugin"), """{"FileVersion":3,"Version":1,"FriendlyName":"Fixture"}""");
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        await WaitFor(() => !vm.IsProjectCreationPluginLoading);
        Check(!vm.CanCreateProjectConfiguration && vm.CreateProjectToolTip.Contains("EnhancedInput") &&
            vm.CreateProjectToolTip.Contains("4.25.4") && vm.ProjectCreationActionLabel == "Corriger automatiquement",
            "Missing inherited plugin blocks creation with an engine-specific tooltip and an automatic fix");
        var pack = vm.ProjectCreationFeaturePacks.Single(item => item.Pack.Id == "unreal.feature.input");
        pack.IsSelected = true;
        Check(vm.ProjectCreationActionLabel == "Voir les fonctionnalités" && vm.ProjectCreationActionHint.Contains(pack.Name),
            "An explicitly selected pack is named and kept intact");
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        Check(vm.ProjectCreatorTabIndex == 1 && pack.IsSelected && !vm.CanCreateProjectConfiguration,
            "The feature action goes to the relevant tab without silently removing the pack");
        pack.IsSelected = false;
        vm.ProjectCreatorTabIndex = 0;
        await TestProjectPluginDependencies(vm, legacy, plugins);
        // Optionally exercise the installed 4.25 inventory. The output remains inside the test directory.
        if (Environment.GetEnvironmentVariable("CYENGINEHUB_QA_UE425_ROOT") is { Length: > 0 } root)
        {
            vm.SelectedProjectCreationEngine = new(legacy.Engine with { Id = "qa:4.25", RootPath = root });
            await WaitFor(() => !vm.IsProjectCreationPluginLoading);
            Check(vm.ProjectCreationPlugins.Count > 1 && vm.ProjectCreationActionLabel == "Corriger automatiquement" &&
                vm.CreateProjectToolTip.Contains("EnhancedInput"), "The local UE 4.25 inventory reproduces the missing EnhancedInput issue");
        }
        var ini = vm.ProjectCreationIniDocuments.First();
        ini.Content += "\n[Fixture]\nKeepManualSetting=True\n";
        var content = ini.Content;
        await ImGuiDiagnostics.ClickAsync(window, "command/CreateProjectCommand");
        Check(!Directory.Exists(Path.Combine(Output, vm.NewProjectName)), "The disabled button cannot create a project");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-blocked.png"));
        var selectedEngine = vm.SelectedProjectCreationEngine!;
        var manual = vm.ProjectCreationPlugins.First(item => item.Name != "EnhancedInput");
        manual.IsActive = false;
        pack.IsSelected = true;
        await ImGuiDiagnostics.ClickAsync(window, "check/UseEnginePluginDefaults");
        Check(vm.UseEnginePluginDefaults && vm.CanCreateProjectConfiguration && !vm.HasProjectCreationAction &&
            vm.NewProjectPlugins.Length == 0 && vm.NewProjectDisabledPlugins.Length == 0 && ini.Content == content,
            "The main checkbox bypasses profile, pack and manual plugin choices without clearing INI edits");
        await ImGuiDiagnostics.ClickAsync(window, "tab/Plugins");
        Check(!ImGuiDiagnostics.Elements(window).Contains("field/ProjectCreationPluginSearchQuery"),
            "The Plugins tab hides overrides when the engine owns plugin selection");
        await ImGuiDiagnostics.ClickAsync(window, "check/UseEnginePluginDefaults");
        Check(!vm.UseEnginePluginDefaults && !vm.CanCreateProjectConfiguration && pack.IsSelected &&
            vm.NewProjectPlugins.Contains("EnhancedInput") && vm.NewProjectDisabledPlugins.Contains(manual.Name),
            "Switching back from Plugins restores all overrides and validation");
        manual.ResetToDefaultCommand.Execute(null);
        pack.IsSelected = false;
        await ImGuiDiagnostics.ClickAsync(window, "tab/Projet & profil");
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        Check(vm.CanCreateProjectConfiguration && !vm.NewProjectPlugins.Contains("EnhancedInput") &&
            vm.SelectedProjectCreationConfiguration!.Profile.EnabledPlugins.Contains("EnhancedInput") &&
            ini.Content == content && vm.ProjectCreationNotice.Contains("EnhancedInput"),
            "One click repairs only the draft and keeps the original profile and edited INI");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-repaired.png"));
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        Check(!vm.CanCreateProjectConfiguration && vm.NewProjectPlugins.Contains("EnhancedInput"), "Undo restores the original request");
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        ini.Content = "invalid";
        Check(!vm.CanCreateProjectConfiguration && vm.CreateProjectToolTip.Contains(ini.FileName), "Invalid INI is named in the tooltip");
        await ImGuiDiagnostics.ClickAsync(window, "command/RepairProjectCreationCommand");
        Check(vm.ProjectCreatorTabIndex == 3 && vm.SelectedProjectIniDocument == ini && ini.Content == "invalid",
            "The INI action opens the affected file without discarding changes");
        ini.Content = content;
        Check(vm.CanCreateProjectConfiguration, "Correcting the INI re-enables creation immediately");
        await ImGuiDiagnostics.ClickAsync(window, "command/CreateProjectCommand");
        var marker = Path.Combine(Output, "LegacyBlueprint", "LegacyBlueprint.uproject");
        await WaitFor(() => File.Exists(marker) && !vm.IsProjectCreatorVisible);
        using var project = JsonDocument.Parse(await File.ReadAllTextAsync(marker));
        Check(project.RootElement.GetProperty("EngineAssociation").GetString() == "4.25" &&
            !project.RootElement.GetProperty("Plugins").EnumerateArray().Any(item => item.GetProperty("Name").GetString() == "EnhancedInput") &&
            (await File.ReadAllTextAsync(Path.Combine(Output, "LegacyBlueprint", "Config", ini.FileName))).Contains("KeepManualSetting=True"),
            "The repaired .uproject omits unavailable defaults and keeps the selected engine and manual INI");

        vm.ShowProjectsCommand.Execute(null);
        vm.ToggleProjectCreatorCommand.Execute(null);
        vm.ProjectCreatorTabIndex = 0;
        vm.SelectedProjectCreationEngine = selectedEngine;
        vm.NewProjectName = "InheritedPlugins";
        await ImGuiDiagnostics.ClickAsync(window, "check/UseEnginePluginDefaults");
        await WaitFor(() => !vm.IsProjectCreationPluginLoading);
        var settings = vm.ProjectCreationIniDocuments.First();
        var original = settings.Content;
        settings.Content = "invalid";
        Check(!vm.CanCreateProjectConfiguration && vm.CreateProjectToolTip.Contains(settings.FileName),
            "Engine defaults preserve INI validation");
        settings.Content = original;
        await ImGuiDiagnostics.ClickAsync(window, "expander/ProjectCreationAdvanced");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "project-creation-engine-defaults.png"));
        await ImGuiDiagnostics.ClickAsync(window, "command/CreateProjectCommand");
        var inheritedMarker = Path.Combine(Output, "InheritedPlugins", "InheritedPlugins.uproject");
        await WaitFor(() => File.Exists(inheritedMarker) && !vm.IsProjectCreatorVisible);
        using var inherited = JsonDocument.Parse(await File.ReadAllTextAsync(inheritedMarker));
        Check(inherited.RootElement.GetProperty("EngineAssociation").GetString() == "4.25" &&
            !inherited.RootElement.TryGetProperty("Plugins", out _) &&
            !inherited.RootElement.TryGetProperty("DisableEnginePluginsByDefault", out _),
            "The creator writes a real .uproject without either plugin override key");
    }

    static async Task TestProjectPluginDependencies(MainWindowViewModel vm, ProjectCreationEngineOptionViewModel legacy, string plugins)
    {
        var standard = vm.SelectedProjectCreationConfiguration!;
        var pluginPath = Path.Combine(plugins, "Fixture.uplugin");
        async Task Rescan() => await (Task)typeof(MainWindowViewModel).GetMethod("RefreshProjectCreationEnginePluginsAsync", Private)!
            .Invoke(vm, [legacy.Engine])!;
        await File.WriteAllTextAsync(pluginPath,
            """{"FileVersion":3,"EnabledByDefault":true,"Plugins":[{"Name":"EnhancedInput","Enabled":true}]}""");
        await Rescan();
        Check(vm.ProjectCreationActionLabel == "Voir les plugins" && vm.CreateProjectToolTip.Contains("Fixture nécessite EnhancedInput"),
            "A hard dependency cannot be removed as an inherited default");
        await File.WriteAllTextAsync(pluginPath,
            """{"FileVersion":3,"EnabledByDefault":true,"Plugins":[{"Name":"Helper","Enabled":true},{"Name":"Optional","Enabled":true,"Optional":true}]}""");
        await File.WriteAllTextAsync(Path.Combine(plugins, "Helper.uplugin"), """{"FileVersion":3,"Version":1}""");
        await Rescan();
        vm.SelectedProjectCreationConfiguration = new(standard.Profile with
        {
            IsBuiltIn = false, EnabledPlugins = [], DisabledPlugins = ["Helper"],
        });
        Check(!vm.CanCreateProjectConfiguration && vm.ProjectCreationActionHint.Contains("Réactiver Helper"),
            "The repair previews an installed dependency disabled by the profile");
        vm.RepairProjectCreationCommand.Execute(null);
        Check(vm.CanCreateProjectConfiguration && vm.NewProjectPlugins.Contains("Helper") && !vm.NewProjectDisabledPlugins.Contains("Helper"),
            "Restoring a required plugin works while an absent optional plugin is ignored");
        vm.ProjectCreationPlugins.Single(item => item.Name == "Helper").IsActive = false;
        Check(!vm.CanCreateProjectConfiguration && vm.ProjectCreationActionLabel == "Voir les plugins",
            "A manual dependency override needs an explicit user choice");
        vm.SelectedProjectCreationConfiguration = standard;
        Check(vm.ProjectCreationActionLabel == "Corriger automatiquement", "Changing profile discards previous repair state");
    }
}
