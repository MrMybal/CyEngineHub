using System.Runtime.InteropServices;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed unsafe class ImGuiClipboard : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate nint GetText(nint context);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetText(nint context, nint text);
    private readonly GetText _get;
    private readonly SetText _set;
    private nint _utf8;

    public ImGuiClipboard()
    {
        _get = Read;
        _set = Write;
        var platform = Gui.GetPlatformIO();
        platform.PlatformGetClipboardTextFn = (void*)Marshal.GetFunctionPointerForDelegate(_get);
        platform.PlatformSetClipboardTextFn = (void*)Marshal.GetFunctionPointerForDelegate(_set);
    }

    private nint Read(nint context)
    {
        if (_utf8 != 0) Marshal.FreeCoTaskMem(_utf8);
        return _utf8 = Marshal.StringToCoTaskMemUTF8(SDL3.SDL.GetClipboardText() ?? "");
    }

    private void Write(nint context, nint utf8) =>
        SDL3.SDL.SetClipboardText(Marshal.PtrToStringUTF8(utf8) ?? "");

    public void Dispose()
    {
        if (_utf8 != 0) Marshal.FreeCoTaskMem(_utf8);
        _utf8 = 0;
    }
}
