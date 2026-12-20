using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using CyEngineHub.Unreal.Models;

namespace CyEngineHub.Unreal.Detection;

// Installed engines may have only a custom registry association after an update.
// Read just the BuildPatch metadata prefix. A plugin manifest is not an engine.
public static class EpicInstallManifest
{
    internal static bool Matches(string root, EngineVersion version)
    {
        if (!version.IsKnown || Directory.Exists(Path.Combine(root, ".git")) || File.Exists(Path.Combine(root, ".git"))) return false;
        var app = ExpectedApp(version);
        if (MatchesFile(Path.Combine(root, ".cyenginehub-install.manifest"), app)) return true;
        var store = Path.Combine(root, ".egstore");
        try
        {
            return Directory.Exists(store) && !File.GetAttributes(store).HasFlag(FileAttributes.ReparsePoint) &&
                Directory.EnumerateFiles(store, "*.manifest").Any(file => MatchesFile(file, app));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private static byte[] ExpectedApp(EngineVersion version) => Encoding.ASCII.GetBytes($"UE_{version.Major}.{version.Minor}\0");

    // A distribution can be repackaged without recompiling UnrealEditor.
    // The launcher CL then differs from the compiler CL in Build.version.
    public static string? HubBuildVersion(UnrealEngineInstallation engine)
    {
        if (engine.Type != EngineInstallationType.EpicBinary) return null;
        var path = Path.Combine(engine.RootPath, ".cyenginehub-install.manifest");
        if (!MatchesFile(path, ExpectedApp(engine.Version), out var build)) return null;
        return build;
    }

    private static bool MatchesFile(string file, byte[] app) => MatchesFile(file, app, out _);

    private static bool MatchesFile(string file, byte[] app, out string? build)
    {
        build = null;
        try
        {
            if (!File.Exists(file) || File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) return false;
            using var input = File.OpenRead(file);
            Span<byte> header = stackalloc byte[37];
            input.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x44BEC00C || header[36] > 1) return false;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            if (size is < 37 or > 4096 || size + (long)BinaryPrimitives.ReadUInt32LittleEndian(header[12..]) != input.Length) return false;
            input.Position = size;
            using var compressed = header[36] == 1 ? new ZLibStream(input, CompressionMode.Decompress, true) : null;
            // Section size, version, feature level, file-data flag and app ID precede the FString.
            Span<byte> metadata = stackalloc byte[18 + app.Length];
            Stream payload = compressed ?? (Stream)input;
            payload.ReadExactly(metadata);
            var sectionSize = BinaryPrimitives.ReadInt32LittleEndian(metadata);
            if (sectionSize < metadata.Length || BinaryPrimitives.ReadInt32LittleEndian(metadata[14..]) != app.Length ||
                !metadata[18..].SequenceEqual(app)) return false;
            if (sectionSize >= metadata.Length + 4)
            {
                Span<byte> length = stackalloc byte[4];
                payload.ReadExactly(length);
                var count = BinaryPrimitives.ReadInt32LittleEndian(length);
                if (count is > 1 and <= 512 && metadata.Length + 4 + count <= sectionSize)
                {
                    Span<byte> value = stackalloc byte[count];
                    payload.ReadExactly(value);
                    if (value[^1] == 0) build = Encoding.ASCII.GetString(value[..^1]);
                }
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return false; }
    }
}
