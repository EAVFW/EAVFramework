using EAVFramework.Conformance.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>The settings of a data source in the options of a context.</summary>
public abstract class OptionsSuite(DataSource source) : DataSourceSuite(source)
{
    /// <summary>Entity Framework builds its services once for all options that are alike, and that takes a while.</summary>
    [TestMethod]
    public async Task ContextsThatAreConfiguredAlikeShareTheirServices()
    {
        var database = await CreateDatabaseAsync();
        using var first = CreateContext(database);
        using var second = CreateContext(database);

        Assert.AreSame(first.GetService<IModelSource>(), second.GetService<IModelSource>());
    }

    private DbContext CreateContext(TestDatabase database)
    {
        var options = new DbContextOptionsBuilder();
        options.ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning));
        Source.Configure(options, database.ConnectionString, database.Schema);
        return new DbContext(options.Options);
    }
}
