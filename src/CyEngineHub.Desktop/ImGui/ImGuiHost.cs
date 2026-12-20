using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using CyEngineHub.Desktop.ViewModels;
using Hexa.NET.ImGui;
using SDL3;
using Silk.NET.OpenGLES;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed class ImGuiHost(string layout, Action<string>? nativeAction = null)
{
    internal ImGuiSurface Surface { get; } = new(layout, nativeAction);

    internal void Process(SDL.Event e, float scale)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.WindowFocusLost:
                Surface.Input(io => { io.AddFocusEvent(false); for (var n = 0; n < 5; n++) io.AddMouseButtonEvent(n, false); });
                break;
            case SDL.EventType.WindowFocusGained: Surface.Input(io => io.AddFocusEvent(true)); break;
            case SDL.EventType.WindowMouseLeave:
                Surface.Input(io => io.AddMousePosEvent(-float.MaxValue, -float.MaxValue)); break;
            case SDL.EventType.MouseMotion:
                Surface.Input(io => io.AddMousePosEvent(e.Motion.X / scale, e.Motion.Y / scale)); break;
            case SDL.EventType.MouseButtonDown:
            case SDL.EventType.MouseButtonUp:
                var index = e.Button.Button switch { 1 => 0, 3 => 1, 2 => 2, 4 => 3, 5 => 4, _ => -1 };
                if (index >= 0) Surface.Input(io => { io.AddMousePosEvent(e.Button.X / scale, e.Button.Y / scale); io.AddMouseButtonEvent(index, e.Button.Down); });
                break;
            case SDL.EventType.MouseWheel:
                var direction = (int)e.Wheel.Direction == 1 ? -1 : 1;
                Surface.Input(io => io.AddMouseWheelEvent(direction * e.Wheel.X, direction * e.Wheel.Y));
                break;
            case SDL.EventType.TextInput:
                var text = Marshal.PtrToStringUTF8(e.Text.Text);
                if (!string.IsNullOrEmpty(text)) Surface.Input(io => io.AddInputCharactersUTF8(text));
                break;
            case SDL.EventType.KeyDown:
            case SDL.EventType.KeyUp:
                if (!e.Key.Repeat) SendKey(e.Key.Key, e.Key.Mod, e.Key.Down);
                break;
        }
    }

    internal void SendKey(SDL.Keycode code, SDL.Keymod mods, bool down)
    {
        var key = MapKey(code);
        Surface.Input(io =>
        {
            io.AddKeyEvent(ImGuiKey.ModCtrl, (mods & SDL.Keymod.Ctrl) != 0);
            io.AddKeyEvent(ImGuiKey.ModShift, (mods & SDL.Keymod.Shift) != 0);
            io.AddKeyEvent(ImGuiKey.ModAlt, (mods & SDL.Keymod.Alt) != 0);
            io.AddKeyEvent(ImGuiKey.ModSuper, (mods & SDL.Keymod.GUI) != 0);
            if (key != ImGuiKey.None) io.AddKeyEvent(key, down);
        });
    }
    internal static ImGuiKey MapKey(SDL.Keycode key)
    {
        if (key is >= SDL.Keycode.A and <= SDL.Keycode.Z) return ImGuiKey.A + (int)(key - SDL.Keycode.A);
        if (key is >= SDL.Keycode.Alpha0 and <= SDL.Keycode.Alpha9) return ImGuiKey.Key0 + (int)(key - SDL.Keycode.Alpha0);
        if (key is >= SDL.Keycode.F1 and <= SDL.Keycode.F12) return ImGuiKey.F1 + (int)(key - SDL.Keycode.F1);
        return key switch
        {
            SDL.Keycode.Tab => ImGuiKey.Tab, SDL.Keycode.Left => ImGuiKey.LeftArrow, SDL.Keycode.Right => ImGuiKey.RightArrow,
            SDL.Keycode.Up => ImGuiKey.UpArrow, SDL.Keycode.Down => ImGuiKey.DownArrow,
            SDL.Keycode.Pageup => ImGuiKey.PageUp, SDL.Keycode.Pagedown => ImGuiKey.PageDown,
            SDL.Keycode.Home => ImGuiKey.Home, SDL.Keycode.End => ImGuiKey.End,
            SDL.Keycode.Delete => ImGuiKey.Delete, SDL.Keycode.Backspace => ImGuiKey.Backspace,
            SDL.Keycode.Insert => ImGuiKey.Insert, SDL.Keycode.Space => ImGuiKey.Space,
            SDL.Keycode.Return or SDL.Keycode.KpEnter => ImGuiKey.Enter, SDL.Keycode.Escape => ImGuiKey.Escape,
            SDL.Keycode.LCtrl => ImGuiKey.LeftCtrl, SDL.Keycode.RCtrl => ImGuiKey.RightCtrl,
            SDL.Keycode.LShift => ImGuiKey.LeftShift, SDL.Keycode.RShift => ImGuiKey.RightShift,
            SDL.Keycode.LAlt => ImGuiKey.LeftAlt, SDL.Keycode.RAlt => ImGuiKey.RightAlt,
            _ => ImGuiKey.None,
        };
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "GL resources are released with their native context in Release.")]
internal sealed unsafe class ImGuiSurface
{
    private readonly string _layout;
    private readonly Action<string>? _nativeAction;
    private readonly ConcurrentQueue<Action<ImGuiIOPtr>> _input = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _nextFrame;
    private ImGuiGlRenderer? _renderer;
    private ImGuiWorkspace? _workspace;
    private ImGuiClipboard? _clipboard;
    private ImGuiContextPtr _context;
    private double _previous;
    private long _lastInput;
    internal object? Model { get; set; }
    internal ImGuiWorkspace? Workspace => _workspace;
    internal List<string> DrawnBrowserText { get; } = [];
    internal Dictionary<string, Vector4> NativeElements { get; } = new(StringComparer.Ordinal);
    internal Action? CustomDraw { get; set; }
    internal Action<GL, int, int>? CaptureRequested { get; set; }
    internal Action? FrameCompleted { get; set; }
    internal Exception? RenderFailure { get; private set; }
    internal int Frames { get; private set; }
    internal int LastImageUploads { get; private set; }
    internal int TotalImageUploads { get; private set; }
    public ImGuiSurface(string layout, Action<string>? nativeAction)
    {
        _layout = layout; _nativeAction = nativeAction;
    }
    internal void Invalidate() => _nextFrame = 0;
    internal bool Due(long now) => now >= _nextFrame;
    internal void Input(Action<ImGuiIOPtr> input)
    {
        _input.Enqueue(input);
        _lastInput = Environment.TickCount64;
        Invalidate();
    }
    internal void Initialize()
    {
        _context = Gui.CreateContext(); Gui.SetCurrentContext(_context);
        var io = Gui.GetIO(); io.Handle->IniFilename = null; io.Handle->LogFilename = null;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        CyUiNative.VerifyAbi();
        ImGuiTheme.Apply();
        io.BackendFlags |= ImGuiBackendFlags.RendererHasTextures;
        CyUiNative.LoadFonts();
        _clipboard = new ImGuiClipboard();
        _renderer = new ImGuiGlRenderer(GL.GetApi(SDL.GLGetProcAddress));
        if (CustomDraw is null) _workspace = new ImGuiWorkspace(_layout, _renderer.Image, _nativeAction);
    }
    internal void Render(int width, int height, int pixelWidth, int pixelHeight)
    {
        if (_renderer is null) return;
        _nextFrame = Environment.TickCount64 + (Environment.TickCount64 - _lastInput < 1600 ? 16 : 80);
        Gui.SetCurrentContext(_context);
        var io = Gui.GetIO(); var now = _clock.Elapsed.TotalSeconds;
        io.DeltaTime = (float)Math.Clamp(now - _previous, .001, .2); _previous = now;
        io.DisplaySize = new(width, height);
        io.DisplayFramebufferScale = new((float)pixelWidth / width, (float)pixelHeight / height);
        while (_input.TryDequeue(out var input)) input(io);
        _renderer.BeginFrame();
        if (Model is MainWindowViewModel preferences) ImGuiTheme.Apply(preferences.InterfaceTheme, preferences.UseCompactInterface, preferences.InterfaceLanguage == "Français" ? "fr" : "en");
        else ImGuiTheme.Apply();
        Gui.NewFrame();
        try
        {
            if (CustomDraw is { } draw)
            {
                Gui.SetNextWindowPos(Vector2.Zero); Gui.SetNextWindowSize(io.DisplaySize);
                Gui.Begin("###browser-chrome", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoSavedSettings);
                draw(); Gui.End();
            }
            else _workspace?.Draw(Model, io.DisplaySize);
        }
        catch (Exception exception)
        {
            RenderFailure = exception;
            // Keep diagnostics local; authentication payloads are never displayed here.
        }
        CyUiNative.Notifications();
        Gui.Render();
        _renderer.Render(Gui.GetDrawData(), 0, pixelWidth, pixelHeight);
        LastImageUploads = _renderer.ImageUploadCount;
        TotalImageUploads += LastImageUploads;
        Frames++;
        CaptureRequested?.Invoke(_renderer.Api, pixelWidth, pixelHeight);
        FrameCompleted?.Invoke();
        if (_renderer.HasDeferredUploads) Invalidate();
    }
    internal void Release()
    {
        if (_context.Handle == null) return;
        Gui.SetCurrentContext(_context);
        _renderer?.Dispose(); _renderer = null;
        _workspace?.Dispose(); _workspace = null;
        _clipboard?.Dispose(); _clipboard = null;
        ImGuiTheme.Release();
        Gui.DestroyContext(_context); _context = default;
    }
}
