using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CyEngineHub.Desktop;

// CyInstaller 0.1.0 posts WM_CLOSE to every unowned window of its caller,
// including Avalonia's hidden dispatcher window. Keep that infrastructure alive
// until the main window has saved work and completed its normal shutdown.
[SupportedOSPlatform("windows")]
internal sealed class WindowsUpdateCloseFilter : IDisposable
{
    private readonly Func<bool> _updating;
    private readonly Func<IntPtr> _mainWindow;
    private readonly HookCallback _callback;
    private IntPtr _hook;

    internal WindowsUpdateCloseFilter(Func<bool> updating, Func<IntPtr> mainWindow)
    {
        _updating = updating;
        _mainWindow = mainWindow;
        _callback = Filter;
        // This hook observes only messages retrieved by our own UI thread.
        _hook = SetWindowsHookExW(3, _callback, IntPtr.Zero, GetCurrentThreadId()); // WH_GETMESSAGE
        if (_hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private IntPtr Filter(int code, IntPtr removed, IntPtr message)
    {
        if (code >= 0 && removed == (IntPtr)1 && _updating())
        {
            var window = Marshal.ReadIntPtr(message);
            if (Marshal.ReadInt32(message, IntPtr.Size) == 0x10 && window != _mainWindow() && !IsWindowVisible(window))
            {
                Marshal.WriteInt32(message, IntPtr.Size, 0); // WM_NULL
                Trace.WriteLine("Preserved hidden UI infrastructure during updater close.");
            }
        }
        return CallNextHookEx(_hook, code, removed, message);
    }

    public void Dispose()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        GC.KeepAlive(_callback);
    }

    private delegate IntPtr HookCallback(int code, IntPtr removed, IntPtr message);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(int id, HookCallback callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr removed, IntPtr message);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
