using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Manifests;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// An app goes from <c>upgrade-1.json</c> to <c>upgrade-2.json</c> while there are records in its tables.
/// Version 2 has a longer and required name, a whole number that became a decimal, a new attribute, a new key,
/// a new lookup to a new entity, and a base entity that no longer has a table of its own.
/// </summary>
public abstract class ManifestUpgradeSuite(DataSource source) : DataSourceSuite(source)
{
    private static int databases;

    [TestMethod]
    public async Task TheRecordsOfVersionOneAreKept()
    {
        var database = await DatabaseAsync();
        var ids = await FillVersionOneAsync(database,
            new { name = "Bat", code = "B1", price = 12.5, stock = 3 },
            new { name = "Ball", code = "B2" });

        await using var app = await StartVersionTwoAsync(database);

        var client = app.ClientFor(TestUser.Administrator);
        var bat = await client.ReadAsync("Products", ids[0]);
        Assert.AreEqual("Bat", bat.Value<string>("name"));
        Assert.AreEqual(12.5m, bat.Value<decimal>("price"));
        Assert.AreEqual(3m, bat.Value<decimal>("stock"));
        Assert.IsNull(bat.Value<bool?>("discontinued"));
        Assert.AreEqual("B2", (await client.ReadAsync("Products", ids[1])).Value<string>("code"));
    }

    [TestMethod]
    public async Task AnOldRecordCanUseWhatIsNewInVersionTwo()
    {
        var database = await DatabaseAsync();
        var ids = await FillVersionOneAsync(database, new { name = "Bat", code = "B1", stock = 3 });

        await using var app = await StartVersionTwoAsync(database);

        var client = app.ClientFor(TestUser.Administrator);
        var name = new string('n', 200);
        var category = await client.CreateAsync("Categories", new { name = "Sport" });
        await client.UpdateAsync("Products", ids[0], new { name, stock = 2.5, discontinued = true, categoryid = category });

        var record = await client.ReadAsync("Products", ids[0], "$expand=category");
        Assert.AreEqual(name, record.Value<string>("name"));
        Assert.AreEqual(2.5m, record.Value<decimal>("stock"));
        Assert.IsTrue(record.Value<bool>("discontinued"));
        Assert.AreEqual("Sport", record["category"]!.Value<string>("name"));
    }

    [TestMethod]
    public async Task TheRulesOfVersionTwoCountFromNowOn()
    {
        var database = await DatabaseAsync();
        await FillVersionOneAsync(database, new { name = "Bat", code = "B1" });

        await using var app = await StartVersionTwoAsync(database);

        var client = app.ClientFor(TestUser.Administrator);
        Assert.AreEqual(HttpStatusCode.InternalServerError, (await client.PostAsync("Products", new { name = "Copy", code = "B1" })).Status);
        Assert.AreEqual(HttpStatusCode.InternalServerError, (await client.PostAsync("Products", new { code = "B3" })).Status);
        Assert.AreEqual(HttpStatusCode.InternalServerError,
            (await client.PostAsync("Products", new { name = "Lost", code = "B4", categoryid = Guid.NewGuid() })).Status);
        Assert.AreEqual(1, (await client.QueryAsync("Products", "$count=true")).Count);
    }

    [TestMethod]
    public async Task RecordsAreKeptWhenTheirBaseLosesItsTable()
    {
        var database = await DatabaseAsync();
        Guid id;
        await using (var first = await StartAsync(database, "upgrade-1.json"))
            id = await first.ClientFor(TestUser.Administrator).CreateAsync("People", new { name = "Ada", country = "DK", email = "ada@example.test" });

        await using var app = await StartVersionTwoAsync(database);

        var client = app.ClientFor(TestUser.Administrator);
        var record = await client.ReadAsync("People", id);
        Assert.AreEqual("Ada", record.Value<string>("name"));
        Assert.AreEqual("DK", record.Value<string>("country"));
        Assert.AreEqual("ada@example.test", record.Value<string>("email"));
        await client.CreateAsync("People", new { name = "Grace" });
        CollectionAssert.AreEqual(new[] { "Ada", "Grace" }, (await client.QueryAsync("Parties", "$orderby=name")).Values("name"));
    }

    [TestMethod]
    public async Task AnAppCanStartAgainOnTheSameDatabase()
    {
        var database = await DatabaseAsync();
        var ids = await FillVersionOneAsync(database, new { name = "Bat", code = "B1" });

        await using (await StartVersionTwoAsync(database))
        {
        }
        await using var again = await StartVersionTwoAsync(database);

        Assert.AreEqual("Bat", (await again.ClientFor(TestUser.Administrator).ReadAsync("Products", ids[0])).Value<string>("name"));
    }

    [TestMethod]
    public async Task ANewAppStartsWithBothVersions()
    {
        await using var app = await StartVersionTwoAsync(await DatabaseAsync());

        var client = app.ClientFor(TestUser.Administrator);
        var category = await client.CreateAsync("Categories", new { name = "Sport", products = new[] { new { name = "Bat", stock = 1.5 } } });

        var record = await client.ReadAsync("Categories", category, "$expand=products");
        Assert.AreEqual(1.5m, record["products"]!.Single().Value<decimal>("stock"));
    }

    // Each test changes the tables, so it gets an empty database of its own.
    private Task<TestDatabase> DatabaseAsync() => CreateDatabaseAsync($"_{Interlocked.Increment(ref databases)}");

    private static async Task<Guid[]> FillVersionOneAsync(TestDatabase database, params object[] products)
    {
        await using var app = await StartAsync(database, "upgrade-1.json");
        var client = app.ClientFor(TestUser.Administrator);
        var ids = new List<Guid>();
        foreach (var product in products)
            ids.Add(await client.CreateAsync("Products", product));
        return [.. ids];
    }

    private static Task<EavApp> StartVersionTwoAsync(TestDatabase database) => StartAsync(database, "upgrade-2.json", "upgrade-1.json");

    /// <summary>Starts an app with the manifests of its history, newest first.</summary>
    private static async Task<EavApp> StartAsync(TestDatabase database, params string[] manifests)
    {
        var history = new List<JToken>();
        foreach (var manifest in manifests)
            history.Add(await ManifestFile.LoadAsync(manifest));
        return await EavApp.StartAsync(database, history);
    }
}
