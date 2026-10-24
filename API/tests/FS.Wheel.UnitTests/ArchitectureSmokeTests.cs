using FS.Wheel.Core;
using Xunit;

namespace FS.Wheel.UnitTests;

public sealed class ArchitectureSmokeTests
{
    [Fact]
    public void CoreDoesNotReferenceApiOrInfrastructure()
    {
        var referencedAssemblies = typeof(CoreAssembly)
            .Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToArray();

        Assert.DoesNotContain("FS.Wheel.Api", referencedAssemblies);
        Assert.DoesNotContain("FS.Wheel.Infrastructure", referencedAssemblies);
    }
}
