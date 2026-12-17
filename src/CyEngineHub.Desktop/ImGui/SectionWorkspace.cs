using System.Numerics;
using System.Windows.Input;
using CyEngineHub.Desktop.ViewModels;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed unsafe partial class ImGuiWorkspace
{
    private static bool ToggleButton(string label, bool selected, Vector2 size = default)
    {
        if (!selected) return Gui.Button(label, size);
        var fill = ImGuiTheme.Selected;
        Gui.PushStyleColor(ImGuiCol.Button, fill);
        Gui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(fill, CyUiNative.Colour(CyUiRole.Text), .06f));
        Gui.PushStyleColor(ImGuiCol.ButtonActive, fill);
        var clicked = Gui.Button(label, size);
        Gui.PopStyleColor(3);
        var min = Gui.GetItemRectMin();
        var max = Gui.GetItemRectMax();
        var y = max.Y - UiScale;
        Gui.GetWindowDrawList().AddLine(new(min.X + 2, y), new(max.X - 2, y), Gui.GetColorU32(ImGuiTheme.Accent), 2 * UiScale);
        return clicked;
    }

    private void DrawQuixelSubTabs(MainWindowViewModel vm)
    {
        foreach (var tab in new[] { (Id: "assets", Label: "Mes assets", Selected: vm.IsQuixelAssetsTabSelected, Command: "ShowQuixelAssetsTabCommand"),
                                    (Id: "collections", Label: "Collections", Selected: vm.IsQuixelCollectionsTabSelected, Command: "ShowQuixelCollectionsTabCommand") })
        {
            var command = UiBinding.Read(vm, "{Binding " + tab.Command + "}") as ICommand;
            Gui.BeginDisabled(command?.CanExecute(null) != true);
            if (ToggleButton(tab.Label, tab.Selected)) Execute(vm, "{Binding " + tab.Command + "}");
            Record("action/" + tab.Command);
            Record("library-subtab/" + tab.Id);
            if (tab.Selected) Record("library-subtab-selected/" + tab.Id);
            Gui.EndDisabled();
            Gui.SameLine();
        }
        Gui.TextDisabled("|"); Gui.SameLine();
        ActionButton(vm, "Inventaire Fab (web)", "OpenMegascansFabCommand"); Gui.SameLine();
        ActionButton(vm, "Fichiers téléchargés via Fab", "ShowMegascansFabDownloadsCommand");
    }

    private void SectionTab(string id, string label, string subtitle, bool selected, Action activate)
    {
        var height = Gui.GetTextLineHeightWithSpacing() * (string.IsNullOrEmpty(subtitle) ? 1 : 2) + 12 * UiScale;
        if (Gui.Selectable("###" + id, selected, ImGuiSelectableFlags.None, new(Gui.GetContentRegionAvail().X, height))) _actions.Enqueue(activate);
        Record("section-tab/" + id);
        if (selected) Record("section-selected/" + id);
        var min = Gui.GetItemRectMin(); var max = Gui.GetItemRectMax();
        var draw = Gui.GetWindowDrawList();
        draw.PushClipRect(min, max, true);
        var hovered = Gui.IsItemHovered();
        var fill = selected ? ImGuiTheme.Selected : CyUiNative.Colour(hovered ? CyUiRole.Hover : CyUiRole.Raised);
        draw.AddRectFilled(min, max, Gui.GetColorU32(fill), 3);
        if (selected) draw.AddRectFilled(min, new Vector2(min.X + 3 * UiScale, max.Y), Gui.GetColorU32(ImGuiTheme.Accent));
        if (Gui.IsItemFocused())
        {
            Record("section-focused/" + id);
            draw.AddRect(min + Vector2.One, max - Vector2.One, Gui.GetColorU32(ImGuiCol.Text), 3, ImDrawFlags.None, UiScale);
        }
        var text = min + new Vector2(9 * UiScale, 5 * UiScale);
        var foreground = Gui.GetColorU32(ImGuiCol.Text);
        draw.AddText(text, foreground, Elide(label, max.X - text.X - 4));
        if (!string.IsNullOrEmpty(subtitle)) draw.AddText(text + new Vector2(0, Gui.GetTextLineHeightWithSpacing()),
            selected || hovered ? foreground : Gui.GetColorU32(ImGuiTheme.Muted), Elide(subtitle, max.X - text.X - 4));
        draw.PopClipRect();
    }

    private void DrawSection(MainWindowViewModel vm, UiNode page, bool settings)
    {
        // Persistent navigation and content have separate scroll regions, both full height.
        var compactSettings = settings && Gui.GetContentRegionAvail().X < 800 * UiScale;
        var navigationWidth = settings ? compactSettings ? 155 : 220 : 185;
        Gui.BeginChild(settings ? "settings-navigation" : "library-sources", new(navigationWidth * UiScale, 0), ImGuiChildFlags.Borders);
        Gui.TextDisabled(settings ? "PARAMÈTRES" : "SOURCES"); Gui.Separator();
        if (settings)
        {
            foreach (var category in vm.SettingsCategories)
            {
                var current = category;
                SectionTab("settings/" + category.Id, category.Label, compactSettings ? "" : category.Description,
                    ReferenceEquals(vm.SelectedSettingsCategory, category), () => vm.SelectedSettingsCategory = current);
                if (compactSettings && Gui.IsItemHovered()) TextTooltip(category.Description);
            }
        }
        else
        {
            void Source(string id, string label, string subtitle, bool selected, string command, bool available = true)
            {
                if (available) SectionTab("source/" + id, label, "", selected, () =>
                {
                    if (selected && vm.IsRemoteFabProductVisible) vm.CloseRemoteFabProductCommand.Execute(null);
                    if (selected && vm.IsLibraryQuixelSelected && vm.IsQuixelCollectionsTabSelected) vm.ShowQuixelAssetsTabCommand.Execute(null);
                    if (UiBinding.Read(vm, "{Binding " + command + "}") is ICommand action && action.CanExecute(null)) action.Execute(null);
                });
            }
            Source("Fab", "Fab", "My Library", vm.IsLibraryFabSelected, "ShowLibraryFabCommand", vm.IsFabLibrarySourceAvailable);
            Source("Unity", "Unity Store", "Asset Store", vm.IsLibraryUnitySelected, "ShowLibraryUnityCommand", vm.IsUnityLibrarySourceAvailable);
            Source("Quixel", "Megascans", "Compte Epic", vm.IsLibraryQuixelSelected, "ShowLibraryQuixelCommand", vm.IsQuixelLibrarySourceAvailable);
            Source("Local", "Packages locaux", "Fichiers et bibliothèques", vm.IsLibraryLocalSelected, "ShowLibraryLocalCommand");
            foreach (var connector in vm.MarketplaceConnectors.Where(item => item.IsEnabled))
            {
                var current = connector;
                var selected = vm.LibrarySource == "Connector:" + connector.Id ||
                    vm.IsLibraryFabWebSelected && connector.Id == "cyenginehub.marketplace-megascans-fab";
                SectionTab("source/" + connector.Id, connector.Name, "",
                    selected, () =>
                    {
                        if (selected && vm.IsRemoteFabProductVisible) vm.CloseRemoteFabProductCommand.Execute(null);
                        if (current.OpenLibraryCommand.CanExecute(null)) current.OpenLibraryCommand.Execute(null);
                    });
            }
            var noteHeight = Gui.CalcTextSize("Les connexions et dossiers par défaut se configurent dans Paramètres.", false, Gui.GetContentRegionAvail().X).Y;
            Gui.SetCursorPosY(Math.Max(Gui.GetCursorPosY(), Gui.GetCursorPosY() + Gui.GetContentRegionAvail().Y - noteHeight - Gui.GetStyle().ItemSpacing.Y - 1));
            Gui.Separator();
            Gui.TextWrapped("Les connexions et dossiers par défaut se configurent dans Paramètres.");
            Record("library-source-help");
        }
        Gui.EndChild();
        Record(settings ? "pane/settings/navigation" : "pane/library/navigation");
        Gui.SameLine();
        Gui.BeginChild(settings ? "settings-content" : "library-content", new(0, 0), ImGuiChildFlags.None);
        if (settings)
        {
            var body = page.Children.Single(node => node["Grid.Row"] == "1");
            if (!DrawOrganizedSettings(vm, page)) DrawChildren(body.Children.Single(node => node["Grid.Column"] == "1"), vm);
        }
        else
        {
            if (Gui.Button("Groupes de packs · Alpha")) OpenPackGroups(vm);
            Record("pack-groups/open");
            var product = vm.IsRemoteFabProductVisible || vm.IsConnectorLibrarySelected && vm.SelectedConnectorLibrary?.IsProductVisible == true;
            if (!product && !(vm.IsRemoteMarketplaceContentVisible && vm.IsSelectedRemoteConnectionReady && vm.IsRemoteFabCatalogVisible))
            { DrawSizeAnalysisMenu(vm, "packs"); DrawLibraryViewModes(vm); }
            if (!string.IsNullOrEmpty(vm.RemoteCatalogNotice) && vm.IsLibraryRemoteSelected)
            {
                Gui.PushStyleColor(ImGuiCol.Text, ImGuiTheme.Warning);
                Gui.TextWrapped(vm.RemoteCatalogNotice);
                Gui.PopStyleColor(); Gui.Separator();
            }
            DrawNode(page.Children.Single(node => node["Grid.Column"] == "1"), vm);
        }
        Gui.EndChild();
        Record(settings ? "pane/settings/content" : "pane/library/content");
    }
}
