using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

[TestClass]
public static class Run
{
    [AssemblyCleanup]
    public static async Task CleanUpAsync()
    {
        await ConformanceSuite.StopAllAsync();
        await TestedSources.CleanUpAsync();
    }
}
