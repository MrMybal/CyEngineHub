using CyEngineHub.Core.Processes;

namespace CyEngineHub.Core.Tests;

public sealed class PortableInstanceTests
{
    [Fact]
    public void CopiesHaveIndependentOwnershipWhileTheSameCopyActivatesItsOwner()
    {
        var identity = "CyEngineHub.PortableTest." + Guid.NewGuid().ToString("N");
        var root = Path.Combine(Path.GetTempPath(), identity);
        using var first = new SingleInstanceHost(identity, Path.Combine(root, "A"));
        using var repeated = new SingleInstanceHost(identity, Path.Combine(root, "A", "."));
        using var second = new SingleInstanceHost(identity, Path.Combine(root, "B"));
        using var installed = new SingleInstanceHost(identity);
        Assert.True(first.IsPrimary);
        Assert.False(repeated.IsPrimary);
        Assert.True(second.IsPrimary);
        Assert.True(installed.IsPrimary);
    }
}
