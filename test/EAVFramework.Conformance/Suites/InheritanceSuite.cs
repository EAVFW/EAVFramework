using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// Entities that extend another entity: table per type (Party with Person and Company) and table per
/// concrete type (Vehicle with Car and Truck). A client sees no difference.
/// </summary>
public abstract class InheritanceSuite(DataSource source) : ConformanceSuite(source)
{
    [DataTestMethod]
    [DataRow("People", "country", "email", DisplayName = "Table per type")]
    [DataRow("Cars", "wheels", "doors", DisplayName = "Table per concrete type")]
    public async Task ADerivedRecordHasTheAttributesOfItsBase(string collection, string inherited, string own)
    {
        var id = await Client.CreateAsync(collection, new JObject { ["name"] = "Derived", [inherited] = "4", [own] = "5" });
        var created = await Client.ReadAsync(collection, id);
        await Client.UpdateAsync(collection, id, new JObject { [inherited] = "6" });
        await Client.UpdateAsync(collection, id, new JObject { [own] = "7" });
        var changed = await Client.ReadAsync(collection, id);

        Assert.AreEqual("4 5", $"{created[inherited]} {created[own]}");
        Assert.AreEqual("Derived 6 7", $"{changed["name"]} {changed[inherited]} {changed[own]}");
    }

    [DataTestMethod]
    [DataRow("Parties", "People", "Companies", DisplayName = "Table per type")]
    [DataRow("Vehicles", "Cars", "Trucks", DisplayName = "Table per concrete type")]
    public async Task TheBaseCollectionHoldsEveryDerivedRecord(string all, string first, string second)
    {
        var name = Unique("mixed");
        await Client.CreateAsync(first, new { name = $"{name}-1" });
        await Client.CreateAsync(second, new { name = $"{name}-2" });

        var page = await Client.QueryAsync(all, $"$filter=startswith(name,'{name}')&$orderby=name&$count=true");
        var derived = await Client.QueryAsync(first, $"$filter=startswith(name,'{name}')");

        Assert.AreEqual($"{name}-1,{name}-2", page.List("name"));
        Assert.AreEqual(2, page.Count);
        Assert.AreEqual($"{name}-1", derived.List("name"));
    }

    [DataTestMethod]
    [DataRow("Parties", "Companies", DisplayName = "Table per type")]
    [DataRow("Vehicles", "Trucks", DisplayName = "Table per concrete type")]
    public async Task ADeletedRecordIsGoneFromBothCollections(string all, string derived)
    {
        var id = await Client.CreateAsync(derived, new { name = "Derived" });

        (await Client.DeleteAsync(derived, id)).Require(HttpStatusCode.OK);

        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.GetAsync($"{all}/records/{id}")).Status);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.GetAsync($"{derived}/records/{id}")).Status);
    }

    [TestMethod]
    public async Task ALookupToTheBaseAcceptsAnyDerivedRecord()
    {
        var person = await Client.CreateAsync("People", new { name = "Ada", country = "GB" });
        var company = await Client.CreateAsync("Companies", new { name = "Acme", country = "DK" });
        var first = await Client.CreateAsync("Orders", new { name = "First", customerid = person });
        var second = await Client.CreateAsync("Orders", new { name = "Second", customerid = company });

        var orders = await Client.QueryAsync("Orders", $"$filter=id eq {first} or id eq {second}&$orderby=name&$expand=customer");

        Assert.AreEqual("Ada,Acme", string.Join(",", orders.Items.Select(order => order["customer"]!.Value<string>("name"))));
    }

    [TestMethod]
    public async Task RecordsAreFoundByAnAttributeOfTheBase()
    {
        var name = Unique("filter");
        await Client.CreateAsync("Trucks", new { name, wheels = 6, payload = 12.5m });
        await Client.CreateAsync("Trucks", new { name, wheels = 10, payload = 30m });

        var page = await Client.QueryAsync("Trucks", $"$filter=name eq '{name}' and wheels gt 6 and payload gt 20");

        Assert.AreEqual("10", page.List("wheels"));
    }
}
