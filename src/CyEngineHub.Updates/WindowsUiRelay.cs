using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace CyEngineHub.Updates;

// CyInstaller's Windows GUI copies itself outside the installation, starts that
// copy and exits. Only follow a direct child with the same name and exact bytes;
// another installation's updater must never become this application's session.
[SupportedOSPlatform("windows")]
internal static class WindowsUiRelay
{
    internal static Process? Find(int parentId, string executableName, DateTime startedUtc, byte[] executableHash)
    {
        using var snapshot = CreateToolhelp32Snapshot(2, 0); // TH32CS_SNAPPROCESS
        if (snapshot.IsInvalid) return null;
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>(), Name = "" };
        if (!Process32First(snapshot, ref entry)) return null;
        do
        {
            if (entry.ParentId != parentId || !string.Equals(entry.Name, executableName, StringComparison.OrdinalIgnoreCase)) continue;
            Process? child = null;
            var matched = false;
            try
            {
                child = Process.GetProcessById((int)entry.Id);
                if (child.StartTime.ToUniversalTime() < startedUtc || child.MainModule?.FileName is not { } path) continue;
                using var file = File.OpenRead(path);
                if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(file), executableHash)) continue;
                matched = true;
                return child;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception or IOException or UnauthorizedAccessException) { }
            finally { if (!matched) child?.Dispose(); }
        } while (Process32Next(snapshot, ref entry));
        return null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        internal uint Size, Usage, Id;
        internal IntPtr DefaultHeap;
        internal uint ModuleId, Threads, ParentId;
        internal int Priority;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Name;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(SafeFileHandle snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(SafeFileHandle snapshot, ref ProcessEntry entry);
}
