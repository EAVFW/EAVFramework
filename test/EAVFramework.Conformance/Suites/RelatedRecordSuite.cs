using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Records saved together with the records they relate to, and what a relation protects.</summary>
public abstract class RelatedRecordSuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task ANewRecordBringsItsLines()
    {
        var order = await Client.CreateAsync("Orders", new
        {
            name = "Nested",
            orderlines = new[] { new { name = "First", quantity = 1 }, new { name = "Second", quantity = 2 } }
        });

        Assert.AreEqual("First,Second", await LinesAsync(order));
    }

    [TestMethod]
    public async Task ANewRecordBringsTheRecordItPointsTo()
    {
        var category = Unique("category");

        var product = await Client.CreateAsync("Products", new { name = "Lamp", category = new { name = category } });

        var record = await Client.ReadAsync("Products", product, "$expand=category");
        Assert.AreEqual(category, record["category"]!.Value<string>("name"));
        Assert.AreEqual(1, (await Client.QueryAsync("Categories", $"$filter=name eq '{category}'")).Items.Count);
    }

    [TestMethod]
    public async Task APatchAddsChangesAndRemovesLines()
    {
        var order = await Client.CreateAsync("Orders", new
        {
            name = "Order",
            orderlines = new[] { new { name = "Changed", quantity = 1 }, new { name = "Removed", quantity = 1 }, new { name = "Untouched", quantity = 1 } }
        });
        var lines = (await Client.QueryAsync("OrderLines", $"$filter=orderid eq {order}")).Items
            .ToDictionary(line => line.Value<string>("name")!);

        await Client.UpdateAsync("Orders", order, new JObject
        {
            ["orderlines"] = new JArray(
                new JObject { ["id"] = lines["Changed"]["id"], ["quantity"] = 5 },
                new JObject { ["name"] = "Added", ["quantity"] = 7 }),
            ["orderlines@deleted"] = new JArray($"{lines["Removed"]["id"]}@{lines["Removed"]["rowversion"]}")
        });

        var after = await Client.QueryAsync("OrderLines", $"$filter=orderid eq {order}&$orderby=name");
        Assert.AreEqual("Added,Changed,Untouched", after.List("name"));
        Assert.AreEqual("7,5,1", after.List("quantity"));
    }

    [TestMethod]
    public async Task APatchChangesTheRecordItPointsTo()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Before" });
        var product = await Client.CreateAsync("Products", new { name = "Lamp", categoryid = category });

        await Client.UpdateAsync("Products", product, new { category = new { id = category, name = "After" } });

        Assert.AreEqual("After", (await Client.ReadAsync("Categories", category)).Value<string>("name"));
    }

    [TestMethod]
    public async Task ALookupCanBeMovedAndCleared()
    {
        var first = await Client.CreateAsync("Categories", new { name = "First" });
        var second = await Client.CreateAsync("Categories", new { name = "Second" });
        var product = await Client.CreateAsync("Products", new { name = "Lamp", categoryid = first });

        await Client.UpdateAsync("Products", product, new { categoryid = second });
        var moved = await Client.ReadAsync("Products", product);
        await Client.UpdateAsync("Products", product, new { categoryid = (Guid?)null });
        var cleared = await Client.ReadAsync("Products", product);

        Assert.AreEqual(second, (Guid)moved["categoryid"]!);
        Assert.IsFalse(cleared.ContainsKey("categoryid"));
    }

    [TestMethod]
    public async Task ARecordCanPointToItsOwnKind()
    {
        var parent = await Client.CreateAsync("Categories", new { name = "Parent" });
        var child = await Client.CreateAsync("Categories", new { name = "Child", parentid = parent });

        var record = await Client.ReadAsync("Categories", child, "$expand=parent");
        var children = await Client.ReadAsync("Categories", parent, "$expand=categories");

        Assert.AreEqual("Parent", record["parent"]!.Value<string>("name"));
        Assert.AreEqual("Child", children["categories"]!.Single().Value<string>("name"));
    }

    [TestMethod]
    public async Task ALookupMustPointToARecordThatExists()
    {
        var name = Unique("dangling");

        var response = await Client.PostAsync("Products", new { name, categoryid = Guid.NewGuid() });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        Assert.AreEqual(0, (await Client.QueryAsync("Products", $"$filter=name eq '{name}'")).Items.Count);
    }

    [TestMethod]
    public async Task DeletingARecordTakesItsLinesWhenTheManifestCascades()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order", orderlines = new[] { new { name = "Line" } } });

        (await Client.DeleteAsync("Orders", order)).Require(HttpStatusCode.OK);

        Assert.AreEqual("", await LinesAsync(order));
    }

    [TestMethod]
    public async Task ARecordThatIsPointedToCannotBeDeletedWithoutACascade()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Used" });
        await Client.CreateAsync("Products", new { name = "Lamp", categoryid = category });

        var response = await Client.DeleteAsync("Categories", category);

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        await Client.ReadAsync("Categories", category);
    }

    private async Task<string> LinesAsync(Guid order) =>
        (await Client.QueryAsync("OrderLines", $"$filter=orderid eq {order}&$orderby=name")).List("name");
}
