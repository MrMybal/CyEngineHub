using System.Runtime.InteropServices;
using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.Views;

public abstract class SdlWebView
{
    internal abstract nint Attach(nint parent);
    internal abstract void Detach();
    internal abstract void UpdateBounds();
}

// WebView2 needs a child HWND. All controls surrounding it belong to the same CyUI frame.
public abstract class BrowserWindow : SdlWindow
{
    protected sealed class BrowserButton
    {
        public required string Content { get; set; }
        public bool IsVisible { get; set; } = true;
        public bool IsEnabled { get; set; } = true;
        public event EventHandler? Click;
        internal void Invoke()
        {
            if (IsEnabled && IsVisible) Click?.Invoke(this, EventArgs.Empty);
        }
    }

    private SdlWebView? _browserView;
    private nint _child;
    private float _top;
    private (int X, int Y, int Height) _bounds;
    protected List<BrowserButton> Toolbar { get; } = [];
    protected string Status { get; set; } = "";
    protected string Note { get; set; } = "";
    private protected IReadOnlyCollection<BrowserDownloadViewModel> Downloads { get; init; } = [];

    protected BrowserWindow()
    {
        Content = new ImGuiHost("Browser");
        Content.Surface.CustomDraw = Draw;
        Closed += (_, _) => SetBrowser(null);
    }

    protected BrowserButton AddButton(string label, Action action)
    {
        var button = new BrowserButton { Content = label };
        button.Click += (_, _) => action();
        Toolbar.Add(button);
        return button;
    }

    protected void SetBrowser(SdlWebView? view)
    {
        _browserView?.Detach();
        _browserView = null;
        _bounds = default;
        _child = view?.Attach(NativeHandle) ?? 0;
        _browserView = view;
    }

    protected override void AfterFrame(int width, int height)
    {
        if (!OperatingSystem.IsWindows() || _child == 0) return;
        var y = Math.Clamp((int)Math.Ceiling(_top * height / Height), 0, height - 1);
        if (_bounds == (width, y, height)) return;
        if (MoveWindow(_child, 0, y, width, height - y, true))
        {
            _bounds = (width, y, height);
            _browserView?.UpdateBounds();
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool MoveWindow(nint window, int x, int y, int width, int height, bool repaint);

    private void Draw()
    {
        var surface = Content.Surface;
        surface.DrawnBrowserText.Clear();
        surface.NativeElements.Clear();
        float right = 0;
        foreach (var button in Toolbar)
        {
            if (!button.IsVisible) continue;
            var label = ImGuiWorkspace.NormalizeLabel(button.Content);
            if (right > 0 && right + Gui.CalcTextSize(label).X + 30 < Gui.GetWindowWidth()) Gui.SameLine();
            Gui.BeginDisabled(!button.IsEnabled);
            if (CyUiNative.Button(label)) UiDispatcher.UIThread.Post(button.Invoke);
            var min = Gui.GetItemRectMin();
            var max = Gui.GetItemRectMax();
            right = max.X;
            if (Gui.IsItemVisible()) surface.NativeElements["native/" + button.Content] = new(min.X, min.Y, max.X, max.Y);
            Gui.EndDisabled();
        }
        void Text(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Gui.PushTextWrapPos(0);
            Gui.TextUnformatted(ImGuiWorkspace.NormalizeLabel(text));
            Gui.PopTextWrapPos();
            surface.DrawnBrowserText.Add(text);
        }
        Text(Status);
        Text(Note);
        if (Downloads.Count > 0)
        {
            Gui.BeginChild("downloads", new(0, Math.Min(170, (float)Height / 3)), ImGuiChildFlags.None);
            foreach (var item in Downloads)
            {
                Text(item.Name);
                Text(item.Summary);
                Text(item.Timing);
                Gui.PushStyleColor(ImGuiCol.PlotHistogram, ImGuiTheme.ProgressColor(OperationProgressPolicy.Resolve(item.Status, (float)item.Percent / 100, item.IsIndeterminate)));
                Gui.ProgressBar(item.IsIndeterminate ? -(float)Gui.GetTime() : (float)item.Percent / 100, new(-1, 4), "");
                Gui.PopStyleColor();
                Gui.Separator();
            }
            Gui.EndChild();
        }
        _top = Gui.GetCursorPosY() + 4;
    }
}
