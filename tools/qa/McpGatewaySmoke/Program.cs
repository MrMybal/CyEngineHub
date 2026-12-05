using System.Runtime.InteropServices;
using System.Text.Json;
using CyEngineHub.Core.Ai;

if (args.Length < 1) throw new ArgumentException("Supply the absolute cimgui library path and optional --code-mode.");
var native = Path.GetFullPath(args[0]);
NativeLibrary.SetDllImportResolver(typeof(SdkMcpRegistry).Assembly, (name, _, _) => name == "cimgui" ? NativeLibrary.Load(native) : 0);
var defaults = args.Contains("--defaults", StringComparer.Ordinal);
var codeMode = defaults || args.Contains("--code-mode", StringComparer.Ordinal);
object configuration = defaults ? SdkMcpConfiguration.CreateDefault(Path.GetDirectoryName(native)!) : new { codeMode };
using var insight = new SdkInsightSession();
var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var calls = 0;
object Definition(string name) => new { name, description = "Read or transform a value in the managed host.",
    inputSchema = new { type = "object", properties = new { value = new { type = "integer" } }, additionalProperties = false },
    outputSchema = new { type = "object" }, annotations = new { readOnlyHint = true } };
using var registry = new SdkMcpRegistry(new[] { Definition("hub_echo"), Definition("hub_finish"), Definition("hub_wait") }, async (name, value, token) =>
{
    Interlocked.Increment(ref calls);
    if (name == "hub_wait")
    {
        entered.TrySetResult();
        await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
    }
    return new { value = value.GetProperty("value").GetInt32() + 1 };
}, configuration);
using var session = registry.CreateSession();
var id = 0;
async Task<JsonElement> Request(string method, object parameters, SdkMcpSession? selected = null)
{
    var line = await (selected ?? session).ExchangeAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = ++id, method, @params = parameters }), CancellationToken.None).ConfigureAwait(false);
    using var result = JsonDocument.Parse(line!);
    if (result.RootElement.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.ToString());
    return result.RootElement.GetProperty("result").Clone();
}
object initialize = new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "managed-smoke", version = "1" } };
await Request("initialize", initialize);
var listed = await Request("tools/list", new { });
if (listed.GetProperty("tools").GetArrayLength() != (codeMode ? 6 : 5)) throw new InvalidOperationException("Wrong gateway tool count.");
async Task<JsonElement> Call(string name, object arguments)
{
    var result = await Request("tools/call", new { name, arguments }).ConfigureAwait(false);
    if (result.GetProperty("isError").GetBoolean()) throw new InvalidOperationException(result.ToString());
    return result.GetProperty("structuredContent");
}
var categories = await Call("cy_tools_search", new { view = "categories" });
if (categories.GetProperty("total_functions").GetInt32() != 3) throw new InvalidOperationException("Managed functions lost.");
if (defaults)
{
    var documents = await Call("cy_tools_search", new { view = "documentation" });
    if (documents.GetProperty("total_documents").GetInt32() != 2 || !documents.GetProperty("documentation")[0].GetProperty("readable").GetBoolean())
        throw new InvalidOperationException("Default documentation index failed.");
    var guide = await Call("cy_resources_read", new { uri = "app://cyenginehub/documentation/ai" });
    if (!guide.GetRawText().Contains("CyEngineHub", StringComparison.Ordinal))
        throw new InvalidOperationException("Packaged AI guide is not readable.");
}
var echo = await Call("cy_tools_call", new { name = "hub.echo", arguments = new { value = 2 } });
if (echo.GetProperty("value").GetInt32() != 3) throw new InvalidOperationException("Callback failed.");
echo = await Call("hub_echo", new { value = 4 });
if (echo.GetProperty("value").GetInt32() != 5) throw new InvalidOperationException("Legacy callback failed.");
var before = calls;
var rejected = await Request("tools/call", new { name = "cy_tools_call", arguments = new { name = "hub.echo", arguments = new { value = "invalid" } } });
if (!rejected.GetProperty("isError").GetBoolean() || calls != before) throw new InvalidOperationException("Invalid input invoked callback.");
if (codeMode)
{
    var chain = await Call("cy_tools_execute", new { code = "const a=await tools.call('hub.echo',{value:input}); return (await tools.call('hub.finish',a)).value;", input = 10 });
    if (chain.GetProperty("result").GetInt32() != 12 || chain.GetProperty("calls").GetInt32() != 2)
        throw new InvalidOperationException("Managed API chain failed.");
}
if (await McpCommands.RunAsync(["describe", "hub_echo"], session.ExchangeAsync, CancellationToken.None) != 0)
    throw new InvalidOperationException("CLI deferred describe failed.");
using (var cancelled = registry.CreateSession())
using (var stop = new CancellationTokenSource())
{
    await Request("initialize", initialize, cancelled);
    var running = cancelled.ExchangeAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 999, method = "tools/call",
        @params = new { name = "cy_tools_call", arguments = new { name = "hub.wait", arguments = new { value = 1 } } } }), stop.Token);
    await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
    await stop.CancelAsync();
    using var reply = JsonDocument.Parse((await running.WaitAsync(TimeSpan.FromSeconds(10)))!);
    if (!reply.RootElement.GetProperty("result").GetProperty("isError").GetBoolean())
        throw new InvalidOperationException("Managed cancellation was lost.");
}
Console.WriteLine($"PASS managed/native registry, legacy names, deferred CLI describe, schema and cancellation; Code Mode={codeMode}");
