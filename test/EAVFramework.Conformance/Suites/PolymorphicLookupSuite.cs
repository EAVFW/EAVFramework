using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Lookups to one of several entities, in the three ways the manifest can store them.</summary>
public abstract class PolymorphicLookupSuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task AReferenceIsStoredInATableOfItsOwn()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order 1" });
        var note = await Client.CreateAsync("Notes", new { name = "Note", regarding = new { name = "Order 1", orderid = order } });

        var record = await Client.ReadAsync("Notes", note, "$expand=regarding($expand=order,product)");

        Assert.AreEqual("Order 1", record["regarding"]!["order"]!.Value<string>("name"));
        Assert.IsNull(record["regarding"]!["product"]);
    }

    [TestMethod]
    public async Task AReferenceCanBeMovedToAnotherKindOfRecord()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order 1" });
        var product = await Client.CreateAsync("Products", new { name = "Product 1", code = Unique("p") });
        var note = await Client.CreateAsync("Notes", new { name = "Note", regarding = new { name = "Order 1", orderid = order } });

        await Client.UpdateAsync("Notes", note, new { regarding = new { name = "Product 1", productid = product, orderid = (Guid?)null } });

        var record = await Client.ReadAsync("Notes", note, "$expand=regarding($expand=order,product)");
        Assert.AreEqual("Product 1", record["regarding"]!["product"]!.Value<string>("name"));
        Assert.IsNull(record["regarding"]!["order"]);
    }

    [TestMethod]
    public async Task AnInlineLookupHasAColumnPerKindOfRecord()
    {
        var product = await Client.CreateAsync("Products", new { name = "Product 2", code = Unique("p") });
        var task = await Client.CreateAsync("Tasks", new { name = "Task", productid = product });

        var record = await Client.ReadAsync("Tasks", task, "$expand=order,product");

        Assert.AreEqual("Product 2", record["product"]!.Value<string>("name"));
        Assert.IsNull(record["order"]);
    }

    [TestMethod]
    public async Task ASplitLookupHasATablePerKindOfRecord()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order 3" });
        var attachment = await Client.CreateAsync("Attachments", new { name = "File", regardingid = $"order:{order}" });

        var record = await Client.ReadAsync("Attachments", attachment,
            "$expand=attachmentorderreferences($expand=order),attachmentproductreferences");

        Assert.AreEqual("Order 3", record["attachmentorderreferences"]!.Single()["order"]!.Value<string>("name"));
        Assert.AreEqual(0, record["attachmentproductreferences"]?.Count() ?? 0);
    }

    [TestMethod]
    public async Task ASplitLookupGoesWithTheRecordThatOwnsIt()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order 4" });
        var attachment = await Client.CreateAsync("Attachments", new { name = "File", regardingid = $"order:{order}" });

        (await Client.DeleteAsync("Attachments", attachment)).Require(HttpStatusCode.OK);

        Assert.AreEqual(0, (await Client.QueryAsync("AttachmentOrderReferences", $"$filter=orderid eq {order}")).Items.Count);
        await Client.ReadAsync("Orders", order);
    }

    [TestMethod]
    public async Task RecordsAreFoundThroughAPolymorphicLookup()
    {
        var order = await Client.CreateAsync("Orders", new { name = Unique("order") });
        await Client.CreateAsync("Notes", new { name = "Found", regarding = new { name = "x", orderid = order } });
        await Client.CreateAsync("Tasks", new { name = "Found", orderid = order });

        var notes = await Client.QueryAsync("Notes", $"$filter=regarding/orderid eq {order}");
        var tasks = await Client.QueryAsync("Tasks", $"$filter=orderid eq {order}");

        Assert.AreEqual("Found", notes.List("name"));
        Assert.AreEqual("Found", tasks.List("name"));
    }
}
