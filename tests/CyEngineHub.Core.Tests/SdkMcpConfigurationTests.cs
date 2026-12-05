using CyEngineHub.Core.Ai;

namespace CyEngineHub.Core.Tests;

public sealed class SdkMcpConfigurationTests
{
    [Fact]
    public void ApplicationDefaultsEnableCodeModeAndLazyDocumentation()
    {
        var root = Path.Combine(Path.GetTempPath(), "cyhub-defaults-" + Guid.NewGuid().ToString("N"));
        var config = SdkMcpConfiguration.CreateDefault(root);
        Assert.True(config["codeMode"]!.GetValue<bool>());
        Assert.True(config["documentation"]!["enabled"]!.GetValue<bool>());
        Assert.Equal(2, config["documentation"]!["entries"]!.AsArray().Count);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void DefaultsCreateEncodedCyDocLinkAndExplicitLazyAiResource()
    {
        var root = Path.Combine(Path.GetTempPath(), "cyhub-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "gateway.json");
            File.WriteAllText(file, """{"codeMode":true,"documentation":{"enabled":true}}""");
            var config = SdkMcpConfiguration.Load(file, Path.Combine(root, "App é spaces"));
            var entries = config["documentation"]!["entries"]!.AsArray();
            Assert.Equal(2, entries.Count);
            Assert.EndsWith(Path.Combine("Documentation", "DocAI.md"), entries[0]!["resourcePath"]!.GetValue<string>());
            Assert.Contains("%20", entries[1]!["uri"]!.GetValue<string>());
            Assert.EndsWith("#/en/ai-mcp", entries[1]!["uri"]!.GetValue<string>());
            Assert.False(Directory.Exists(Path.Combine(root, "App é spaces")));
            // Loading metadata must not require the documentation files to exist.
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void DisabledIndexAndExplicitFormatsRemainHostSelected()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """{"codeMode":false,"documentation":{"enabled":false}}""");
            var disabled = SdkMcpConfiguration.Load(file, AppContext.BaseDirectory);
            Assert.False(disabled["codeMode"]!.GetValue<bool>());
            Assert.Null(disabled["documentation"]!["entries"]);
            File.WriteAllText(file, """{"documentation":{"enabled":true,"entries":[{"id":"manual","title":"Manual","uri":"help+app://manual","format":"custom"}]}}""");
            Assert.Equal("custom", SdkMcpConfiguration.Load(file, AppContext.BaseDirectory)["documentation"]!["entries"]![0]!["format"]!.GetValue<string>());
        }
        finally { File.Delete(file); }
    }
}
