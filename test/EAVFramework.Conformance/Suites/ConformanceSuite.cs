using System.Collections.Concurrent;
using System.Net;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Manifests;
using EAVFramework.Conformance.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>A suite whose tests share one app with the manifest <c>conformance.json</c> and an empty database.</summary>
public abstract class ConformanceSuite(DataSource source) : DataSourceSuite(source)
{
    private static readonly ConcurrentDictionary<Type, Lazy<Task<EavApp>>> Apps = new();

    private EavApp? app;

    protected EavApp App => app ?? throw new InvalidOperationException("The app has not started.");

    /// <summary>A client with all permissions.</summary>
    protected EavClient Client => App.ClientFor(TestUser.Administrator);

    /// <summary>Adds the plugins and services a suite needs.</summary>
    protected virtual void Customize(IEAVFrameworkBuilder builder)
    {
    }

    /// <summary>Changes the settings of Entity Framework.</summary>
    protected virtual void Configure(DbContextOptionsBuilder options)
    {
    }

    /// <summary>
    /// The answer to a query, or null after checking that a source without support for it refuses it.
    /// </summary>
    protected async Task<EavPage?> QueryIfSupportedAsync(bool supported, string collection, string query)
    {
        if (supported)
            return await Client.QueryAsync(collection, query);

        var response = await Client.GetAsync($"{collection}?{query}");
        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status, response.ToString());
        StringAssert.Contains(response.ToString(), nameof(NotSupportedException));
        return null;
    }

    [TestInitialize]
    public async Task StartAppAsync() => app = await Apps.GetOrAdd(GetType(), _ => new(CreateAppAsync)).Value;

    internal static async Task StopAllAsync()
    {
        foreach (var started in Apps.Values.Where(started => started.IsValueCreated && started.Value.IsCompletedSuccessfully))
            await (await started.Value).DisposeAsync();
    }

    private async Task<EavApp> CreateAppAsync() =>
        await EavApp.StartAsync(await CreateDatabaseAsync(), [await ManifestFile.LoadAsync("conformance.json")], Customize, Configure);
}
