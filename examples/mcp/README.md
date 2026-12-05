# CyMCPSDK 0.8 gateway

Set `CYHUB_MCP_CONFIG` to the absolute path of `gateway.json` before launching
CyEngineHub. This enables embedded Code Mode and the default documentation index.
Use `codeMode:false` for the five-tool gateway, including builds without QuickJS.
An omitted configuration enables Code Mode and the documentation index by default.
Set `documentation.enabled:false` to omit the index. Builds without QuickJS require
`codeMode:false` in the host configuration.

Connect the CLI through the application's native MCP HTTP or stdio configuration.
The hub's integrated chat uses its API providers; no unsupported CLI dynamic-tool
attachment is assumed. The CLI `call` command accepts gateway tools as ordinary
MCP tools:

```powershell
& .\Mcp\CyEngineHub.Mcp.exe call cy_tools_search --json '{"view":"categories"}'
& .\Mcp\CyEngineHub.Mcp.exe call cy_tools_search --json '{"category":"hub","query":"download"}'
& .\Mcp\CyEngineHub.Mcp.exe describe hub.targets
& .\Mcp\CyEngineHub.Mcp.exe call cy_tools_call --json '{"name":"hub.targets","arguments":{}}'
& .\Mcp\CyEngineHub.Mcp.exe call cy_tools_search --json '{"view":"documentation","kind":"ai"}'
& .\Mcp\CyEngineHub.Mcp.exe call cy_resources_read --json '{"uri":"app://cyenginehub/documentation/ai"}'
```

Load `read-summary.js` as the `code` field of a `cy_tools_execute` call. Only the
returned summary and completed call count reach the agent. Tools use the existing
host policy and cancellation; an error never rolls back or replays completed calls.

For native result filtering, pass `grep` alongside `name`/`arguments` to
`cy_tools_call`, for example `{"text":"error","ignore_case":true,"limit":10,"context_lines":1}`.
Continue with `cy_resources_grep` and the returned `resource.uri`, `nextCursor`, and
the identical filter options. Keep the same MCP connection/principal. Results are
private to the SDK principal in that resource registry and expire; separate CLI invocations over the pipe
create separate sessions. Use a persistent MCP agent session for paginated results.

Custom documentation entries accept `id`, `title`, `uri`, `kind`, `format`,
`mimeType`, `description`, `language`, `version`. Formats include CyDoc, Markdown,
HTML, PDF, OpenAPI and custom labels. Links are never fetched. An explicit absolute
`resourcePath` in the host configuration additionally registers a document for
`cy_resources_read` (4 MiB maximum, lazy immutable snapshot).

See [integration and build options](../../docs/ai-mcp.md).
