using System.Runtime.InteropServices;
using SDL3;
using SkiaSharp;

namespace CyEngineHub.Desktop;

public sealed class HubImage : IDisposable
{
    private readonly SKBitmap _pixels;
    public SKSizeI PixelSize => _pixels.Info.Size;
    internal nint Address => _pixels.GetPixels();
    public HubImage(string path) : this(File.ReadAllBytes(path)) { }
    private HubImage(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        _pixels = Decode(stream, 8192);
    }
    private HubImage(SKBitmap bitmap) => _pixels = bitmap;
    internal static HubImage Logo()
    {
        using var stream = typeof(HubImage).Assembly.GetManifestResourceStream("CyEngineHub.Logo.png")
            ?? throw new InvalidOperationException("Logo CyEngineHub absent.");
        return new HubImage(Decode(stream, 512));
    }
    internal static HubImage Load(Stream stream, int maximumEdge) => new(Decode(stream, maximumEdge));
    private static SKBitmap Decode(Stream stream, int maximumEdge)
    {
        using var codec = SKCodec.Create(stream) ?? throw new ArgumentException("Image illisible.");
        var input = codec.Info;
        if (input.Width <= 0 || input.Height <= 0 || (long)input.Width * input.Height > 100_000_000)
            throw new ArgumentException("Dimensions d’image non prises en charge.");
        var scale = Math.Min(1f, (float)maximumEdge / Math.Max(input.Width, input.Height));
        var size = codec.GetScaledDimensions(scale);
        using var decoded = SKBitmap.Decode(codec, new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul))
            ?? throw new ArgumentException("Décodage de l’image impossible.");
        var target = new SKImageInfo(Math.Max(1, (int)(input.Width * scale)), Math.Max(1, (int)(input.Height * scale)), SKColorType.Rgba8888, SKAlphaType.Unpremul);
        return decoded.Resize(target, new SKSamplingOptions(SKFilterMode.Linear)) ?? throw new ArgumentException("Redimensionnement impossible.");
    }
    internal void WithSurface(Action<nint> action)
    {
        var surface = SDL.CreateSurfaceFrom(_pixels.Width, _pixels.Height, BitConverter.IsLittleEndian ? SDL.PixelFormat.ABGR8888 : SDL.PixelFormat.RGBA8888, Address, _pixels.RowBytes);
        if (surface == 0) return;
        try { action(surface); }
        finally { SDL.DestroySurface(surface); GC.KeepAlive(_pixels); }
    }
    public void Dispose() => _pixels.Dispose();
}

internal static class SdlPicker
{
    private static readonly SDL.DialogFileCallback Callback = Selected;
    public static async Task<string[]> SelectAsync(SdlWindow? owner, bool folders, bool multiple = false,
        string? title = null, bool packages = false)
    {
        var completion = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var properties = SDL.CreateProperties();
        if (properties == 0) throw new IOException(SDL.GetError());
        var state = GCHandle.Alloc(completion);
        SDL.DialogFileFilter[] filters = [];
        GCHandle pinned = default;
        try
        {
            if (owner is not null) SDL.SetPointerProperty(properties, SDL.Props.FileDialogWindowPointer, owner.Handle);
            SDL.SetBooleanProperty(properties, SDL.Props.FileDialogManyBoolean, multiple);
            if (title is not null) SDL.SetStringProperty(properties, SDL.Props.FileDialogTitleString, title);
            if (packages)
            {
                // Both the array and its UTF-8 strings must outlive the asynchronous picker.
                filters = [new("Archives et packages", "zip;7z;rar;unitypackage"), new("Tous les fichiers", "*")];
                pinned = GCHandle.Alloc(filters, GCHandleType.Pinned);
                SDL.SetPointerProperty(properties, SDL.Props.FileDialogFiltersPointer, pinned.AddrOfPinnedObject());
                SDL.SetNumberProperty(properties, SDL.Props.FileDialogNFiltersNumber, filters.Length);
            }
            SDL.ShowFileDialogWithProperties(folders ? SDL.FileDialogType.OpenFolder : SDL.FileDialogType.OpenFile,
                Callback, GCHandle.ToIntPtr(state), properties);
            return await completion.Task.ConfigureAwait(true);
        }
        finally
        {
            SDL.DestroyProperties(properties);
            if (pinned.IsAllocated) pinned.Free();
            foreach (var filter in filters) filter.Dispose();
            state.Free();
        }
    }

    private static void Selected(nint data, nint files, int filter)
    {
        var state = GCHandle.FromIntPtr(data);
        var completion = (TaskCompletionSource<string[]>)state.Target!;
        try
        {
            if (files == 0) throw new IOException(SDL.GetError());
            var selected = new List<string>();
            while (Marshal.ReadIntPtr(files, selected.Count * IntPtr.Size) is var ptr && ptr != 0)
                selected.Add(Marshal.PtrToStringUTF8(ptr)!);
            completion.TrySetResult(selected.ToArray());
        }
        catch (Exception error) { completion.TrySetException(error); }
    }
}
