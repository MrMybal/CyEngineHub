using CyEngineHub.Desktop.ViewModels;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed unsafe partial class ImGuiWorkspace
{
    private const ImGuiTableFlags DiagnosticTable = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH |
        ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings;

    private void DrawInstallationOptions(EngineInstallationOptionViewModel[] options)
    {
        var editing = options.Any(item => item.CanEditSelection);
        Gui.Spacing();
        Gui.PushStyleVar(ImGuiStyleVar.CellPadding, new System.Numerics.Vector2(10, 7) * UiScale);
        if (Gui.BeginTable("engine-components", editing ? 3 : 2, DiagnosticTable))
        {
            if (editing) Gui.TableSetupColumn("Ajout", ImGuiTableColumnFlags.WidthFixed, 46 * UiScale);
            Gui.TableSetupColumn("Composant", ImGuiTableColumnFlags.WidthStretch);
            Gui.TableSetupColumn("État", ImGuiTableColumnFlags.WidthFixed, 125 * UiScale);
            Gui.TableHeadersRow();
            foreach (var item in options)
            {
                Gui.PushID(item.Id);
                Gui.TableNextRow();
                if (editing)
                {
                    Gui.TableNextColumn();
                    if (item.CanEditSelection)
                    {
                        var selected = item.IsSelected;
                        if (Gui.Checkbox("###component", ref selected)) item.IsSelected = selected;
                        Record("engine-option/" + item.Id);
                        if (Gui.IsItemHovered()) Gui.SetTooltip("Ajouter " + item.Name);
                    }
                }
                Gui.TableNextColumn();
                Gui.TextWrapped(item.Name);
                Gui.PushStyleColor(ImGuiCol.Text, ImGuiTheme.Muted);
                Gui.TextWrapped(item.Description);
                Gui.PopStyleColor();
                Gui.TableNextColumn();
                Gui.TextColored(item.IsInstalled ? ImGuiTheme.Success : item.IsSelected ? ImGuiTheme.Warning : ImGuiTheme.Muted, item.Status);
                Record("engine-state/" + item.Id);
                Gui.PopID();
            }
            Gui.EndTable();
        }
        Gui.PopStyleVar();
    }

    private void DrawCompilation(MainWindowViewModel vm, EngineCardViewModel engine, UiNode page)
    {
        Gui.TextColored(ImGuiTheme.AccentLabel, "ÉDITEUR UNREAL");
        DetailActions((engine, "Compiler l’éditeur", "BuildEditorCommand", true),
            (engine, "Générer les fichiers de projet", "GenerateProjectFilesCommand", false),
            (vm, "Voir les opérations", "ShowActionsCommand", false));
        if (engine.IsOfficialEpic) Gui.TextDisabled("Éditeur précompilé par Epic. La compilation de l’éditeur nécessite un moteur source.");
        Gui.Spacing();
        Gui.Separator();
        Gui.Spacing();
        Gui.TextColored(ImGuiTheme.AccentLabel, "CROSS-COMPILATION DU PROJET");
        var compact = Gui.GetContentRegionAvail().X < 600 * UiScale;
        var panel = page.Descendants().Single(node => node["Name"] == "EngineCompilationPanel");
        var fields = panel.Descendants().Where(node => node.Kind == "ComboBox").ToArray();
        if (Gui.BeginTable("build-target", compact ? 1 : 3, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings))
        {
            if (!compact)
            {
                Gui.TableSetupColumn("Projet", ImGuiTableColumnFlags.WidthStretch, 2);
                Gui.TableSetupColumn("Plateforme", ImGuiTableColumnFlags.WidthStretch, 1);
                Gui.TableSetupColumn("Configuration", ImGuiTableColumnFlags.WidthStretch, 1);
            }
            foreach (var field in fields)
            {
                Gui.TableNextColumn();
                Gui.TextDisabled(UiBinding.Path(field["SelectedItem"]) switch
                {
                    "CrossCompileProject" => "Projet associé",
                    "CrossCompilePlatform" => "Plateforme cible",
                    _ => "Configuration"
                });
                DrawNode(field, vm);
            }
            Gui.EndTable();
        }
        Gui.Spacing();
        var checks = vm.CrossCompileChecks;
        if (vm.CrossCompileProject is null) Gui.TextColored(ImGuiTheme.Warning, "Aucun projet associé à ce moteur.");
        if (checks.Count == 0) Gui.TextWrapped(vm.CrossCompileStatus);
        else
        {
            Gui.TextUnformatted("Prérequis pour " + vm.CrossCompilePlatform);
            Gui.PushID("platform");
            DrawCompatibility(checks);
            Gui.PopID();
        }
        Gui.Spacing();
        if (Gui.CollapsingHeader("Aperçu de la commande")) Gui.TextWrapped(vm.CrossCompilePreview);
        DetailActions((vm, "Compiler et packager", "RunCrossCompileCommand", true),
            (vm, "Analyser les prérequis", "RefreshToolchainsCommand", false));
        if (vm.CrossCompilePlatform == "Linux")
        {
            const string guide = "Guide de la toolchain Linux";
            if (Gui.GetItemRectMax().X + ButtonWidth(guide) + Gui.GetStyle().ItemSpacing.X < Gui.GetWindowPos().X + Gui.GetWindowWidth() - 24 * UiScale)
                Gui.SameLine();
            ActionButton(vm, guide, "OpenLinuxToolchainGuideCommand");
        }
        Gui.Spacing();
        Gui.Separator();
        if (vm.SelectedEngineToolchains.FirstOrDefault() is { } tools)
        {
            Gui.TextColored(ImGuiTheme.AccentLabel, "ENVIRONNEMENT COMPLET");
            Gui.TextDisabled(tools.Summary);
            if (Gui.CollapsingHeader("Afficher tous les SDK et compilateurs"))
                DrawCompatibility(tools.Checks);
        }
    }

    private void DrawCompatibility(IReadOnlyList<ToolchainCheckItemViewModel> checks)
    {
        var narrow = Gui.GetContentRegionAvail().X < 720 * UiScale;
        Gui.PushStyleVar(ImGuiStyleVar.CellPadding, new System.Numerics.Vector2(8, 6) * UiScale);
        if (Gui.BeginTable("compatibility", narrow ? 2 : 5, DiagnosticTable))
        {
            Gui.TableSetupColumn("Composant", ImGuiTableColumnFlags.WidthStretch, 1.15f);
            if (!narrow)
            {
                Gui.TableSetupColumn("État", ImGuiTableColumnFlags.WidthFixed, 86 * UiScale);
                Gui.TableSetupColumn("Requis", ImGuiTableColumnFlags.WidthStretch, 1.35f);
                Gui.TableSetupColumn("Installé", ImGuiTableColumnFlags.WidthStretch, 1.15f);
            }
            Gui.TableSetupColumn("Diagnostic", ImGuiTableColumnFlags.WidthStretch, 2.45f);
            Gui.TableHeadersRow();
            for (var index = 0; index < checks.Count; index++)
            {
                var check = checks[index];
                Gui.PushID(index);
                Gui.TableNextRow();
                Gui.TableNextColumn();
                Gui.TextWrapped(check.Label);
                if (!narrow) Gui.TableNextColumn();
                var (color, state) = check.Health switch
                {
                    "Ready" => (ImGuiTheme.Success, "Prêt"),
                    "Missing" => (ImGuiTheme.Error, "Manquant"),
                    _ => (ImGuiTheme.Warning, "À vérifier")
                };
                Gui.TextColored(color, state);
                Gui.TableNextColumn();
                Gui.TextWrapped((narrow ? "Requis · " : "") + check.Required);
                if (!narrow) Gui.TableNextColumn();
                Gui.TextWrapped((narrow ? "Installé · " : "") + check.Installed);
                if (!narrow) Gui.TableNextColumn();
                Gui.TextWrapped(check.Diagnostic);
                if (check.HasRemediation)
                {
                    ActionButton(check, check.RemediationLabel, "ObtainPrerequisiteCommand");
                    Record("command/ObtainPrerequisiteCommand/" + index);
                }
                Gui.PopID();
            }
            Gui.EndTable();
        }
        Gui.PopStyleVar();
    }
}
