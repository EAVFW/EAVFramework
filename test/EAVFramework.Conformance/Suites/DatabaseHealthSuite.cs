using System.Reflection;
using EAVFramework.Conformance.Sources;
using EAVFramework.Infrastructure.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>What <c>WithDatabaseHealthCheck</c> answers about the versions a database has.</summary>
public abstract class DatabaseHealthSuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task TheDatabaseIsHealthyUntilAVersionIsMissing() => await App.WithContextAsync(async context =>
    {
        var database = context.Context.Database;
        await using var services = new ServiceCollection().AddSingleton(context.Context).BuildServiceProvider();
        var check = new MigrationHealthCheck<DynamicContext>(services);

        var upToDate = await check.CheckHealthAsync(new HealthCheckContext());
        Assert.AreEqual(HealthStatus.Healthy, upToDate.Status, upToDate.Description);

        // The key of a migration has a number in front, and the history has the id without it.
        var newest = database.GetInfrastructure().GetRequiredService<IMigrationsAssembly>().Migrations.Last();
        var id = newest.Value.GetCustomAttribute<MigrationAttribute>()!.Id;
        var history = database.GetInfrastructure().GetRequiredService<IHistoryRepository>();
        Assert.AreEqual(1, await database.ExecuteSqlRawAsync(history.GetDeleteScript(id)));

        var behind = await check.CheckHealthAsync(new HealthCheckContext());
        Assert.AreEqual(HealthStatus.Unhealthy, behind.Status);
        Assert.AreEqual("missing migrations", behind.Description);
    });
}
