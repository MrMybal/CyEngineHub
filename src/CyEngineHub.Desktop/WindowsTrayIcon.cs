using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CyEngineHub.Desktop;

// SDL3 exposes menu entries but no tray activation event. Attach the shell icon
// to the actual SDL window so both mouse actions arrive on its UI thread.
[SupportedOSPlatform("windows")]
internal sealed class WindowsTrayIcon : IDisposable
{
    internal const uint Callback = 0x8000 + 0x43;
    private readonly uint _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private readonly SubclassProc _procedure;
    private readonly Action _open;
    private readonly Action _quit;
    private IconData _data;
    private nint _menu;

    private WindowsTrayIcon(nint window, string name, Action open, Action quit)
    {
        _open = open;
        _quit = quit;
        _procedure = ProcessMessage;
        _data = new IconData { Size = (uint)Marshal.SizeOf<IconData>(), Window = window, Id = 1,
            Flags = 7, Message = Callback, Tip = name, Info = "", InfoTitle = "" };
    }

    internal static WindowsTrayIcon? Create(nint window, string name, Action open, Action quit)
    {
        if (window == 0) return null;
        var tray = new WindowsTrayIcon(window, name, open, quit);
        if (tray.Install()) return tray;
        tray.Dispose();
        return null;
    }

    private bool Install()
    {
        _menu = CreatePopupMenu();
        return _menu != 0 && AppendMenuW(_menu, 0, 1, "Ouvrir CyEngineHub") &&
            AppendMenuW(_menu, 0, 2, "Quitter") &&
            ExtractIconExW(Environment.ProcessPath!, 0, 0, out _data.Icon, 1) == 1 && _data.Icon != 0 &&
            SetWindowSubclass(_data.Window, _procedure, Callback, 0) && Shell_NotifyIconW(0, ref _data);
    }

    private nint ProcessMessage(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (_taskbarCreated != 0 && message == _taskbarCreated) Shell_NotifyIconW(0, ref _data);
        if (message != Callback || wParam != _data.Id) return DefSubclassProc(hwnd, message, wParam, lParam);
        if (lParam == 0x0203) _open(); // WM_LBUTTONDBLCLK
        if (lParam == 0x0205 && GetCursorPos(out var cursor)) // WM_RBUTTONUP
        {
            SetForegroundWindow(hwnd);
            var choice = TrackPopupMenu(_menu, 0x102, cursor.X, cursor.Y, 0, hwnd, 0);
            PostMessageW(hwnd, 0, 0, 0);
            if (choice == 1) _open();
            if (choice == 2) _quit();
        }
        return 0;
    }

    public void Dispose()
    {
        if (_data.Window == 0) return;
        Shell_NotifyIconW(2, ref _data);
        RemoveWindowSubclass(_data.Window, _procedure, Callback);
        _data.Window = 0;
        if (_data.Icon != 0) DestroyIcon(_data.Icon);
        if (_menu != 0) DestroyMenu(_menu);
        GC.KeepAlive(_procedure);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    private delegate nint SubclassProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data);
    [DllImport("comctl32")] private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nuint data);
    [DllImport("comctl32")] private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("shell32", ExactSpelling = true)] private static extern bool Shell_NotifyIconW(uint action, ref IconData icon);
    [DllImport("shell32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint ExtractIconExW(string path, int index, nint large, out nint small, uint count);
    [DllImport("user32")] private static extern nint CreatePopupMenu();
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool AppendMenuW(nint menu, uint flags, nuint id, string label);
    [DllImport("user32")] private static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rect);
    [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] private static extern bool PostMessageW(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32")] private static extern bool DestroyIcon(nint icon);
}
