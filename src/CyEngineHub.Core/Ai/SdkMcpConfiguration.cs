using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CyEngineHub.Core.Ai;

/// <summary>Host-selected gateway settings. Documents are registered, never read at startup.</summary>
public static class SdkMcpConfiguration
{
    public static JsonObject FromEnvironment(string? applicationDirectory = null)
    {
        var file = Environment.GetEnvironmentVariable("CYHUB_MCP_CONFIG");
        if (string.IsNullOrEmpty(file)) return CreateDefault(applicationDirectory ?? AppContext.BaseDirectory);
        return Load(file, applicationDirectory ?? AppContext.BaseDirectory);
    }

    public static JsonObject CreateDefault(string applicationDirectory) => Complete(new(), applicationDirectory);

    public static JsonObject Load(string file, string applicationDirectory)
    {
        if (new FileInfo(file).Length > 262144) throw new InvalidDataException("MCP configuration exceeds 256 KiB.");
        var config = JsonNode.Parse(File.ReadAllText(file)) as JsonObject
            ?? throw new InvalidDataException("MCP configuration must be an object.");
        return Complete(config, applicationDirectory);
    }

    private static JsonObject Complete(JsonObject config, string applicationDirectory)
    {
        config["codeMode"] ??= true;
        config["documentation"] ??= new JsonObject();
        if (config["documentation"] is JsonObject options) options["enabled"] ??= true;
        if (config["documentation"] is JsonObject documentation && documentation["enabled"]?.GetValue<bool>() == true &&
            documentation["entries"] is null)
        {
            var root = Path.Combine(Path.GetFullPath(applicationDirectory), "Documentation");
            documentation["entries"] = new JsonArray(
                new JsonObject { ["id"] = "ai-guide", ["title"] = "CyEngineHub agent guide", ["kind"] = "ai",
                    ["uri"] = "app://cyenginehub/documentation/ai", ["format"] = "markdown", ["mimeType"] = "text/markdown",
                    ["resourcePath"] = Path.Combine(root, "DocAI.md"), ["language"] = "en" },
                new JsonObject { ["id"] = "app-manual", ["title"] = "CyEngineHub full manual", ["kind"] = "app",
                    ["uri"] = new Uri(Path.Combine(root, "Documentation.html")).AbsoluteUri + "#/en/ai-mcp",
                    ["format"] = "cydoc", ["mimeType"] = "text/html", ["language"] = "en" });
        }
        return config;
    }
}

/// <summary>One optional process-wide session owned by the application entry point.</summary>
public sealed class SdkInsightSession : IDisposable
{
    private nint _handle;
    public SdkInsightSession()
    {
        var file = Environment.GetEnvironmentVariable("CYHUB_TRACE_FILE");
        if (string.IsNullOrEmpty(file)) return;
        _handle = Start(file);
        if (_handle == 0) Console.Error.WriteLine("CyEngineHub tracing unavailable; continuing without capture.");
    }

    public void Dispose()
    {
        if (_handle == 0) return;
        Stop(_handle);
        _handle = 0;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA2101", Justification = "Native ABI uses UTF-8.")]
    [DllImport("cimgui", EntryPoint = "cyhub_insight_start", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint Start([MarshalAs(UnmanagedType.LPUTF8Str)] string file);
    [DllImport("cimgui", EntryPoint = "cyhub_insight_stop", CallingConvention = CallingConvention.Cdecl)]
    private static extern void Stop(nint session);
}
