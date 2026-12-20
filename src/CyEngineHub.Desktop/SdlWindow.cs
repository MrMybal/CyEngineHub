using System.ComponentModel;
using CyEngineHub.Desktop.ImGui;
using SDL3;

namespace CyEngineHub.Desktop;

public enum WindowState { Normal, Minimized, Maximized }
public readonly record struct PixelPoint(int X, int Y);

public class SdlWindow
{
    private uint _id;
    private nint _context;
    private int _width = 1100, _height = 750;
    private bool _closed;
    private float _coordinateScale = 1;
    internal uint Id => _id;
    internal float CoordinateScale => _coordinateScale;

    private object? _data;
    private string _title = "CyEngineHub";
    private SdlWindow? _owner;
    internal nint Handle { get; private set; }
    public nint NativeHandle => Handle != 0 && OperatingSystem.IsWindows()
        ? SDL.GetPointerProperty(SDL.GetWindowProperties(Handle), SDL.Props.WindowWin32HWNDPointer, 0) : 0;
    internal ImGuiHost Content { get; set; } = null!;
    public object? DataContext
    {
        get => _data;
        set
        {
            _data = value;
            if (Content is not null) Content.Surface.Model = value;
            DataContextChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public string Title
    {
        get => _title;
        set { _title = value; if (Handle != 0) SDL.SetWindowTitle(Handle, value); }
    }
    public double RenderScaling => Handle == 0 ? 1 : _coordinateScale * SDL.GetWindowPixelDensity(Handle);
    public double Width { get => _width; set => Resize((int)value, _height); }
    public double Height { get => _height; set => Resize(_width, (int)value); }
    public double MinWidth { get; set; } = 480;
    public double MinHeight { get; set; } = 320;
    public IEnumerable<SdlWindow> OwnedWindows => SdlApplication.OpenWindows.Where(w => w._owner == this);
    public bool IsVisible { get; private set; }
    public bool IsEnabled { get; set; } = true;
    public bool ShowActivated { get; set; } = true;
    public bool ShowInTaskbar { get; set; } = true;
    public PixelPoint? Position { get; set; }
    public WindowState WindowState
    {
        get => Handle == 0 ? WindowState.Normal :
            SDL.GetWindowFlags(Handle).HasFlag(SDL.WindowFlags.Minimized) ? WindowState.Minimized :
            SDL.GetWindowFlags(Handle).HasFlag(SDL.WindowFlags.Maximized) ? WindowState.Maximized : WindowState.Normal;
        set
        {
            if (Handle == 0) return;
            if (value == WindowState.Minimized) SDL.MinimizeWindow(Handle);
            else if (value == WindowState.Maximized) SDL.MaximizeWindow(Handle);
            else SDL.RestoreWindow(Handle);
        }
    }
    public event EventHandler? DataContextChanged;
    public event EventHandler? Opened;
    public event EventHandler? Activated;
    public event EventHandler? Closed;
    public event EventHandler<CancelEventArgs>? Closing;
    public event Action<SDL.Keycode>? KeyPressed;

    public void Show(SdlWindow? owner = null)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        if (Handle != 0) { SDL.ShowWindow(Handle); IsVisible = true; return; }
        if (SdlApplication.Current is null) throw new InvalidOperationException("Initialisez SDL avant de créer une fenêtre.");
        _owner = owner;
        var flags = SDL.WindowFlags.Resizable | SDL.WindowFlags.Hidden | SDL.WindowFlags.OpenGL | SDL.WindowFlags.HighPixelDensity;
        if (!ShowInTaskbar) flags |= SDL.WindowFlags.Utility;
        Handle = SDL.CreateWindow(Title, _width, _height, flags);
        if (Handle == 0) throw new InvalidOperationException(SDL.GetError());
        try
        {
            if (owner is not null) SDL.SetWindowParent(Handle, owner.Handle);
            UpdateScale(initial: true);
            if (Position is { } position) SDL.SetWindowPosition(Handle, position.X, position.Y);
            using (var logo = HubImage.Logo())
                logo.WithSurface(surface => SDL.SetWindowIcon(Handle, surface));
            _context = SDL.GLCreateContext(Handle);
            if (_context == 0) throw new InvalidOperationException("OpenGL 3.3 · " + SDL.GetError());
            SDL.GLSetSwapInterval(0);
            Content.Surface.Model = DataContext;
            Content.Surface.Initialize();
            _id = SDL.GetWindowID(Handle);
            SdlApplication.Windows.Add(_id, this);
            SDL.StartTextInput(Handle);
            SDL.ShowWindow(Handle);
            IsVisible = true;
            if (ShowActivated) SDL.RaiseWindow(Handle);
            Opened?.Invoke(this, EventArgs.Empty);
        }
        catch { Destroy(); throw; }
    }

    public void Activate()
    {
        if (_closed) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) SDL.RestoreWindow(Handle);
        SDL.RaiseWindow(Handle);
    }
    public void Hide() { if (Handle != 0) SDL.HideWindow(Handle); IsVisible = false; }
    public void Close()
    {
        if (_closed) return;
        var args = new CancelEventArgs();
        Closing?.Invoke(this, args);
        if (!args.Cancel) Destroy();
    }
    internal void Destroy()
    {
        if (_closed) return;
        _closed = true; IsVisible = false;
        SdlApplication.Windows.Remove(_id);
        foreach (var child in OwnedWindows.ToArray()) child.Destroy();
        Closed?.Invoke(this, EventArgs.Empty);
        if (_context != 0)
        {
            SDL.GLMakeCurrent(Handle, _context);
            Content.Surface.Release();
            SDL.GLDestroyContext(_context);
            _context = 0;
        }
        if (Handle != 0) SDL.DestroyWindow(Handle);
        Handle = 0;
    }
    // SDL window units already account for backing-pixel density on e.g. macOS.
    // On Windows a window unit is a screen pixel, including on scaled displays.
    private void UpdateScale(bool initial)
    {
        var scale = SDL.GetWindowDisplayScale(Handle) / SDL.GetWindowPixelDensity(Handle);
        if (!float.IsFinite(scale) || scale <= 0 || !initial && scale == _coordinateScale) return;
        _coordinateScale = scale;
        var width = ToWindowUnits(_width);
        var height = ToWindowUnits(_height);
        var minWidth = ToWindowUnits((int)MinWidth);
        var minHeight = ToWindowUnits((int)MinHeight);
        if (Position is null && SDL.GetDisplayUsableBounds(SDL.GetDisplayForWindow(Handle), out var area))
        {
            var maxWidth = Math.Max(1, area.W - 20);
            var maxHeight = Math.Max(1, area.H - 50);
            width = Math.Min(width, maxWidth);
            height = Math.Min(height, maxHeight);
            minWidth = Math.Min(minWidth, maxWidth);
            minHeight = Math.Min(minHeight, maxHeight);
            if (initial) SDL.SetWindowPosition(Handle, area.X + (area.W - width) / 2, area.Y + (area.H - height) / 2);
        }
        SDL.SetWindowMinimumSize(Handle, minWidth, minHeight);
        if (WindowState == WindowState.Normal) SDL.SetWindowSize(Handle, width, height);
    }
    private int ToWindowUnits(int logical) => Math.Max(1, (int)MathF.Round(logical * _coordinateScale));

    private void Resize(int width, int height)
    {
        _width = width; _height = height;
        if (Handle != 0) SDL.SetWindowSize(Handle, ToWindowUnits(width), ToWindowUnits(height));
    }
    internal void Process(SDL.Event e)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.WindowCloseRequested: Close(); return;
            case SDL.EventType.WindowFocusGained: Activated?.Invoke(this, EventArgs.Empty); break;
            case SDL.EventType.WindowDisplayScaleChanged:
                UpdateScale(initial: false);
                Content.Surface.Invalidate(); return;
            case SDL.EventType.WindowResized:
            case SDL.EventType.WindowPixelSizeChanged:
            case SDL.EventType.WindowExposed:
                Content.Surface.Invalidate(); return;
            case SDL.EventType.KeyDown when !e.Key.Repeat && IsEnabled: KeyPressed?.Invoke(e.Key.Key); break;
        }
        if (!_closed && IsEnabled) Content.Process(e, _coordinateScale);
    }
    internal void Render(long now)
    {
        if (!IsVisible || WindowState == WindowState.Minimized || !Content.Surface.Due(now)) return;
        SDL.GetWindowSize(Handle, out var unitsX, out var unitsY);
        _width = (int)MathF.Round(unitsX / _coordinateScale);
        _height = (int)MathF.Round(unitsY / _coordinateScale);
        SDL.GetWindowSizeInPixels(Handle, out var px, out var py);
        if (_width <= 0 || _height <= 0 || px <= 0 || py <= 0) return;
        SDL.GLMakeCurrent(Handle, _context);
        Content.Surface.Render(_width, _height, px, py);
        SDL.GLSwapWindow(Handle);
        AfterFrame(px, py);
    }
    protected virtual void AfterFrame(int width, int height) { }
}
