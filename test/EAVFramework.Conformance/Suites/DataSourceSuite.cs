using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.ClassLevel)]

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// The base of every suite. A suite is an abstract class that says what the framework does; the classes in
/// <c>SqlServerSuites.cs</c>, <c>PostgreSqlSuites.cs</c> and <c>SqliteSuites.cs</c> run it on a data source.
/// </summary>
public abstract class DataSourceSuite(DataSource source)
{
    protected DataSource Source => source;

    /// <summary>
    /// Finds an empty database for this suite. Without the data source the test is skipped and says why, or
    /// fails when the source is listed in <c>EAV_CONFORMANCE_REQUIRE</c>.
    /// </summary>
    protected async Task<TestDatabase> CreateDatabaseAsync(string suffix = "")
    {
        try
        {
            return await source.CreateDatabaseAsync($"{GetType().Name}{suffix}".ToLowerInvariant());
        }
        catch (DataSourceUnavailableException exception)
        {
            var message = $"{source.Name} is not available: {exception.Message}";
            if (IsRequired)
                Assert.Fail(message);
            Assert.Inconclusive(message);
            throw;
        }
    }

    /// <summary>A text no other test uses, so that the tests of a suite can share a database.</summary>
    protected static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..16]}";

    private bool IsRequired => (Environment.GetEnvironmentVariable("EAV_CONFORMANCE_REQUIRE") ?? "")
        .Split(',', StringSplitOptions.TrimEntries)
        .Contains(source.Name, StringComparer.OrdinalIgnoreCase);
}
