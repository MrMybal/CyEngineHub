using System.Runtime.InteropServices;
using SDL3;
using Key = SDL3.SDL.Keycode;
using KeyModifiers = SDL3.SDL.Keymod;
using System.Numerics;
using Silk.NET.OpenGLES;
using SkiaSharp;

namespace CyEngineHub.Desktop.ImGui;

// Explicit test instrumentation. No network endpoint, background capture or global hooks.
public static class ImGuiDiagnostics
{
    private static ImGuiHost Host(SdlWindow window) => window.Content;
    public static bool IsHosted(SdlWindow window) => window.Content is not null;
    public static IReadOnlyList<string> Elements(SdlWindow window)
    {
        var surface = Host(window).Surface;
        return (surface.Workspace?.Elements ?? surface.NativeElements).Keys.ToArray();
    }
    public static string BrowserText(SdlWindow window) => string.Join('\n', Host(window).Surface.DrawnBrowserText);
    public static int VisibleRows(SdlWindow window, string binding) => Host(window).Surface.Workspace?.VisibleRows.GetValueOrDefault(binding) ?? 0;
    public static Vector4 ElementBounds(SdlWindow window, string element) => Host(window).Surface.Workspace!.Elements[element];
    public static float FontSize(SdlWindow window) => Host(window).Surface.Workspace?.RenderedFontSize ?? 0;
    public static int ImageUploads(SdlWindow window) => Host(window).Surface.LastImageUploads;
    public static int TotalImageUploads(SdlWindow window) => Host(window).Surface.TotalImageUploads;
    public static void ScrollListToEnd(SdlWindow window, string binding) => Host(window).Surface.Workspace?.ScrollToEnd(binding);
    public static async Task FramesAsync(SdlWindow window, int frames = 2)
    {
        var surface = Host(window).Surface;
        var target = surface.Frames + frames;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (surface.Frames < target)
        {
            if (!window.IsVisible) return;
            timeout.Token.ThrowIfCancellationRequested();
            await Task.Delay(30, timeout.Token).ConfigureAwait(true);
        }
        if (surface.RenderFailure is { } failure) throw new InvalidOperationException("ImGui render failed.", failure);
    }
    private static void Push(SDL.Event input)
    {
        if (!SDL.PushEvent(ref input)) throw new InvalidOperationException(SDL.GetError());
    }

    public static async Task ClickAsync(SdlWindow window, string element, bool leadingEdge = false, int clicks = 1, float horizontal = .5f, float vertical = .5f, bool rightButton = false, KeyModifiers modifiers = KeyModifiers.None)
    {
        await FramesAsync(window).ConfigureAwait(true);
        var host = Host(window);
        var elements = host.Surface.Workspace?.Elements ?? host.Surface.NativeElements;
        var key = elements.Keys.FirstOrDefault(key => key == element || key.StartsWith(element + "/", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("ImGui element not visible: " + element);
        var rect = elements[key];
        var position = new Vector2(leadingEdge ? rect.X + 1 : rect.X + (rect.Z - rect.X) * horizontal, rect.Y + (rect.W - rect.Y) * vertical);
        host.Surface.Input(io => { io.AddKeyEvent(Hexa.NET.ImGui.ImGuiKey.ModCtrl, modifiers.HasFlag(KeyModifiers.Ctrl)); io.AddKeyEvent(Hexa.NET.ImGui.ImGuiKey.ModShift, modifiers.HasFlag(KeyModifiers.Shift)); });
        // Let hover/overlap ownership settle after a modal or grid reflow, as with a real pointer move.
        position *= window.CoordinateScale;
        Push(new SDL.Event { Motion = new SDL.MouseMotionEvent {
            Type = SDL.EventType.MouseMotion, WindowID = window.Id, X = position.X, Y = position.Y } });
        void Button(bool down) => Push(new SDL.Event { Button = new SDL.MouseButtonEvent {
            Type = down ? SDL.EventType.MouseButtonDown : SDL.EventType.MouseButtonUp, WindowID = window.Id,
            X = position.X, Y = position.Y, Button = (byte)(rightButton ? 3 : 1), Down = down } });
        await FramesAsync(window, 2).ConfigureAwait(true);
        if (clicks > 1) await Task.Delay(400).ConfigureAwait(true);
        for (var click = 0; click < clicks; click++)
        {
            Button(true);
            await FramesAsync(window, clicks > 1 ? 1 : 3).ConfigureAwait(true);
            Button(false);
            await FramesAsync(window, clicks > 1 ? 1 : 3).ConfigureAwait(true);
        }
        host.Surface.Input(io => { io.AddKeyEvent(Hexa.NET.ImGui.ImGuiKey.ModCtrl, false); io.AddKeyEvent(Hexa.NET.ImGui.ImGuiKey.ModShift, false); });
        await FramesAsync(window).ConfigureAwait(true);
    }
    public static async Task TextAsync(SdlWindow window, string text, KeyModifiers modifiers = KeyModifiers.None)
    {
        var host = Host(window);
        host.SendKey(Key.A, modifiers, true);
        var utf8 = Marshal.StringToCoTaskMemUTF8(text);
        try { window.Process(new SDL.Event { Text = new SDL.TextInputEvent { Type = SDL.EventType.TextInput, Text = utf8 } }); }
        finally { Marshal.FreeCoTaskMem(utf8); }
        host.SendKey(Key.A, KeyModifiers.None, false);
        await FramesAsync(window, 3).ConfigureAwait(true);
    }
    public static async Task KeyAsync(SdlWindow window, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Push(new SDL.Event { Key = new SDL.KeyboardEvent { WindowID = window.Id, Type = SDL.EventType.KeyDown, Key = key, Down = true, Mod = modifiers } });
        await FramesAsync(window, 2).ConfigureAwait(true);
        Push(new SDL.Event { Key = new SDL.KeyboardEvent { WindowID = window.Id, Type = SDL.EventType.KeyUp, Key = key } });
        await FramesAsync(window, 2).ConfigureAwait(true);
    }
    public static Task EscapeAsync(SdlWindow window) => KeyAsync(window, Key.Escape);
    public static async Task PointerGestureAsync(SdlWindow window, string element, float wheel = 0, Vector2 drag = default, float horizontal = .5f, float vertical = .5f)
    {
        var surface = Host(window).Surface;
        var rect = ElementBounds(window, element);
        var center = new Vector2(rect.X + (rect.Z - rect.X) * horizontal, rect.Y + (rect.W - rect.Y) * vertical);
        surface.Input(io => io.AddMousePosEvent(center.X, center.Y));
        await FramesAsync(window, 2).ConfigureAwait(true);
        if (wheel != 0)
        {
            surface.Input(io => io.AddMouseWheelEvent(0, wheel));
            await FramesAsync(window, 3).ConfigureAwait(true);
        }
        if (drag != Vector2.Zero)
        {
            surface.Input(io => io.AddMouseButtonEvent(0, true));
            await FramesAsync(window, 2).ConfigureAwait(true);
            surface.Input(io => io.AddMousePosEvent(center.X + drag.X, center.Y + drag.Y));
            await FramesAsync(window, 2).ConfigureAwait(true);
            surface.Input(io => io.AddMouseButtonEvent(0, false));
            await FramesAsync(window, 3).ConfigureAwait(true);
        }
    }
    public static async Task CaptureAsync(SdlWindow window, string path)
    {
        var surface = Host(window).Surface;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        surface.CaptureRequested = (gl, width, height) =>
        {
            try { Capture(gl, width, height, path); completion.TrySetResult(); }
            catch (Exception exception) { completion.TrySetException(exception); }
        };
        try { await completion.Task.WaitAsync(TimeSpan.FromSeconds(12)).ConfigureAwait(true); }
        finally { surface.CaptureRequested = null; }
    }
    private static unsafe void Capture(GL gl, int width, int height, string path)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, (void*)bitmap.GetPixels());
        using var flipped = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(flipped)) { canvas.Translate(0, height); canvas.Scale(1, -1); canvas.DrawBitmap(bitmap, 0, 0); }
        using var output = File.Create(path);
        flipped.Encode(output, SKEncodedImageFormat.Png, 100);
    }
}
