using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Create, read, change and delete one record.</summary>
public abstract class RecordSuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task ACreatedRecordCanBeRead()
    {
        var id = await Client.CreateAsync("Categories", new { name = "Books" });

        var record = await Client.ReadAsync("Categories", id);

        Assert.AreEqual(id, (Guid)record["id"]!);
        Assert.AreEqual("Books", record.Value<string>("name"));
    }

    [TestMethod]
    public async Task ARecordCanBeReadByItsODataPath()
    {
        var id = await Client.CreateAsync("Categories", new { name = "Books" });

        var record = (await Client.GetAsync($"Categories({id})")).Require(HttpStatusCode.OK);

        Assert.AreEqual("Books", record.Value<string>("name"));
    }

    [TestMethod]
    public async Task TheCallerMayChooseTheId()
    {
        var chosen = Guid.NewGuid();

        var id = await Client.CreateAsync("Categories", new { id = chosen, name = "Chosen" });

        Assert.AreEqual(chosen, id);
        Assert.AreEqual("Chosen", (await Client.ReadAsync("Categories", chosen)).Value<string>("name"));
    }

    [TestMethod]
    public async Task AnIdCanBeUsedOnce()
    {
        var id = await Client.CreateAsync("Categories", new { name = "First" });

        var second = await Client.PostAsync("Categories", new { id, name = "Second" });

        Assert.AreEqual(HttpStatusCode.InternalServerError, second.Status);
        Assert.AreEqual("First", (await Client.ReadAsync("Categories", id)).Value<string>("name"));
    }

    [TestMethod]
    public async Task ARecordThatDoesNotExistIsNotFound() =>
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.GetAsync($"Categories/records/{Guid.NewGuid()}")).Status);

    [TestMethod]
    public async Task AChangeOfARecordThatDoesNotExistIsNotFound() =>
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.PatchAsync("Categories", Guid.NewGuid(), new { name = "Nobody" })).Status);

    [TestMethod]
    public async Task ARecordThatDoesNotExistCannotBeDeleted()
    {
        var id = await Client.CreateAsync("Categories", new { name = "Deleted twice" });

        (await Client.DeleteAsync("Categories", id)).Require(HttpStatusCode.OK);

        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.DeleteAsync("Categories", id)).Status);
    }

    [TestMethod]
    public async Task AnEntityThatIsNotInTheModelIsNotFound()
    {
        var id = Guid.NewGuid();
        var responses = new[]
        {
            await Client.GetAsync("Nothing"),
            await Client.GetAsync($"Nothing/records/{id}"),
            await Client.GetAsync($"Nothing({id})"),
            await Client.GetAsync("Nothing/permissions"),
            await Client.PostAsync("Nothing", new { name = "Nobody" }),
            await Client.PatchAsync("Nothing", id, new { name = "Nobody" }),
            await Client.DeleteAsync("Nothing", id)
        };

        foreach (var response in responses)
            Assert.AreEqual(HttpStatusCode.NotFound, response.Status);
    }

    [TestMethod]
    public async Task APatchChangesOnlyWhatItNames()
    {
        var id = await Client.CreateAsync("People", new { name = "Ada", country = "GB", email = "ada@example.test" });

        await Client.UpdateAsync("People", id, new { email = "lovelace@example.test" });

        var record = await Client.ReadAsync("People", id);
        Assert.AreEqual("Ada", record.Value<string>("name"));
        Assert.AreEqual("GB", record.Value<string>("country"));
        Assert.AreEqual("lovelace@example.test", record.Value<string>("email"));
    }

    [TestMethod]
    public async Task APatchWithNullClearsTheValue()
    {
        var id = await Client.CreateAsync("People", new { name = "Ada", email = "ada@example.test" });

        await Client.UpdateAsync("People", id, new { email = (string?)null });

        Assert.IsFalse((await Client.ReadAsync("People", id)).ContainsKey("email"), "A null is left out of the answer.");
    }

    [TestMethod]
    public async Task ADeletedRecordIsGone()
    {
        var id = await Client.CreateAsync("Categories", new { name = "Short lived" });

        var deleted = await Client.DeleteAsync("Categories", id);

        Assert.AreEqual(id, (Guid)deleted.Require(HttpStatusCode.OK)["id"]!);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.GetAsync($"Categories/records/{id}")).Status);
    }

    [TestMethod]
    public async Task ServerCodeCanSaveSeveralRecordsAtOnce()
    {
        var name = Unique("batch");

        await App.SaveAsync(TestUser.Administrator, context =>
        {
            for (var number = 1; number <= 50; number++)
                context.Add("Categories", new JObject { ["name"] = $"{name}-{number:00}" });
        });

        var page = await Client.QueryAsync("Categories", $"$filter=startswith(name,'{name}')&$count=true&$top=1");
        Assert.AreEqual(50, page.Count);
    }
}
