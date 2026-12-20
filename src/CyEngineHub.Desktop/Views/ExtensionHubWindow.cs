namespace CyEngineHub.Desktop.Views;

public sealed class ExtensionHubWindow : SdlWindow
{
    public ExtensionHubWindow()
    {
        Title = "Extensions — CyEngineHub";
        Width = 1180; Height = 760; MinWidth = 900; MinHeight = 600;
        Content = new ImGui.ImGuiHost("Extensions");
    }
}
