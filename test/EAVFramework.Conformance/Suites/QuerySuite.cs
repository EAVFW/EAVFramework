using System.Globalization;
using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>The OData options a client reads collections with.</summary>
public abstract class QuerySuite(DataSource source) : ConformanceSuite(source)
{
    private const string Shelf = "query-shelf";
    private static readonly SemaphoreSlim Seeding = new(1);

    [TestInitialize]
    public async Task SeedAsync()
    {
        await Seeding.WaitAsync();
        try
        {
            if ((await Client.QueryAsync("Categories", $"$filter=name eq '{Shelf}'")).Items.Count > 0)
                return;

            var furniture = await Client.CreateAsync("Categories", new { name = "Furniture" });
            await Client.CreateAsync("Categories", new { name = "Garden", parentid = furniture });
            await Client.CreateAsync("Products", new { name = "Chair", code = "C-1", price = 50, stock = 10, categoryid = furniture });
            await Client.CreateAsync("Products", new { name = "Table", code = "T-1", price = 150.5, stock = 0, categoryid = furniture });
            await Client.CreateAsync("Products", new { name = "Sofa", code = "S-1", price = 900, stock = 2, categoryid = furniture });
            await Client.CreateAsync("Products", new { name = "Ball", code = "B-1", price = 5 });
            await Client.CreateAsync("Products", new { name = "Kite" });
            var order = await Client.CreateAsync("Orders", new { name = "Order", total = 10 });
            foreach (var quantity in new[] { 3, 1, 2 })
                await Client.CreateAsync("OrderLines", new { name = $"Line {quantity}", quantity, orderid = order });
            await Client.CreateAsync("Categories", new { name = Shelf });
        }
        finally
        {
            Seeding.Release();
        }
    }

    [DataTestMethod]
    [DataRow("name eq 'Chair'", "Chair")]
    [DataRow("name ne 'Chair'", "Ball,Kite,Sofa,Table")]
    [DataRow("price gt 50", "Sofa,Table")]
    [DataRow("price ge 50 and price le 150.5", "Chair,Table")]
    [DataRow("price lt 10 or stock eq 2", "Ball,Sofa")]
    [DataRow("not (price gt 10) and price ne null", "Ball")]
    [DataRow("price eq null", "Kite")]
    [DataRow("price ne null", "Ball,Chair,Sofa,Table")]
    [DataRow("stock ne 10", "Ball,Kite,Sofa,Table")]
    [DataRow("name in ('Sofa','Kite','Missing')", "Kite,Sofa")]
    [DataRow("category/name eq 'Furniture'", "Chair,Sofa,Table")]
    [DataRow("categoryid eq null", "Ball,Kite")]
    [DataRow("price add stock eq 60", "Chair")]
    [DataRow("length(name) eq 4", "Ball,Kite,Sofa")]
    [DataRow("round(price) eq 150 or floor(price) eq 150", "Table")]
    public async Task Filter(string filter, string expected) =>
        Assert.AreEqual(expected, (await Client.QueryAsync("Products", $"$filter={filter}&$orderby=name")).List("name"));

    [DataTestMethod]
    [DataRow("integer mul 2 gt 0", "Large")]
    [DataRow("integer add 1 gt 0", "Large")]
    [DataRow("number div 0 gt 1", "")]
    public async Task AFilterThatCannotCountFailsUnlessTheSourceFindsAnAnswer(string filter, string expected)
    {
        var text = Unique("counts");
        await Client.CreateAsync("Samples", new { name = "Large", text, integer = int.MaxValue, number = 1 });

        await AssertFilterAsync(!Source.FailsWhenItCannotCount, text, filter, expected);
    }

    [DataTestMethod]
    [DataRow("moment add duration'PT1H' eq 2024-06-01T13:00:00Z", "Noon")]
    [DataRow("moment sub 2024-06-01T00:00:00Z gt duration'PT1H'", "Noon")]
    public async Task AFilterCountsWithMomentsWhenTheSourceCan(string filter, string expected)
    {
        var text = Unique("moments");
        await Client.CreateAsync("Samples", new { name = "Noon", text, moment = "2024-06-01T12:00:00Z" });

        await AssertFilterAsync(Source.CountsWithMoments, text, filter, expected);
    }

    /// <summary>Checks what a filter finds, or that it fails when the source does not support it.</summary>
    private async Task AssertFilterAsync(bool supported, string text, string filter, string expected)
    {
        var response = await Client.GetAsync($"Samples?$filter=text eq '{text}' and {filter}");

        if (supported)
            Assert.AreEqual(expected, string.Join(",", response.Require(HttpStatusCode.OK)["items"]!.Select(item => item.Value<string>("name"))));
        else
            Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status, response.ToString());
    }

    [DataTestMethod]
    [DataRow("orderlines/any(l: l/quantity eq 3)", "Order")]
    [DataRow("orderlines/any(l: l/quantity eq 4)", "")]
    [DataRow("orderlines/all(l: l/quantity gt 0)", "Order")]
    [DataRow("orderlines/$count eq 3", "Order")]
    public async Task FilterOnRelatedRecords(string filter, string expected) =>
        Assert.AreEqual(expected, (await Client.QueryAsync("Orders", $"$filter={filter}")).List("name"));

    [DataTestMethod]
    [DataRow("price", "Ball,Chair,Table,Sofa")]
    [DataRow("price desc", "Sofa,Table,Chair,Ball")]
    public async Task OrderByDecimal(string order, string expected)
    {
        if (await QueryIfSupportedAsync(Source.SortsDecimals, "Products", $"$filter=price ne null&$orderby={order}") is { } page)
            Assert.AreEqual(expected, page.List("name"));
    }

    [DataTestMethod]
    [DataRow("stock,name", "Ball,Table,Sofa,Chair")]
    [DataRow("stock desc,name", "Chair,Sofa,Table,Ball")]
    [DataRow("categoryid desc,name desc", "Table,Sofa,Chair,Ball")]
    [DataRow("category/name desc,name", "Chair,Sofa,Table,Ball")]
    public async Task OrderBy(string order, string expected) =>
        Assert.AreEqual(expected, (await Client.QueryAsync("Products", $"$filter=price ne null&$orderby={order}")).List("name"));

    [TestMethod]
    public async Task IdsAreSortedAsTextUnlessTheSourceHasAnOrderOfItsOwn()
    {
        var name = Unique("ids");
        var low = Guid.Parse($"00000001-{Guid.NewGuid().ToString()[9..24]}ffffffffffff");
        var high = Guid.Parse($"00000002-{Guid.NewGuid().ToString()[9..24]}000000000000");
        foreach (var id in new[] { low, high })
            await Client.CreateAsync("Categories", new { id, name });

        var page = await Client.QueryAsync("Categories", $"$filter=name eq '{name}'&$orderby=id");

        Assert.AreEqual(Source.SortsIdsAsText ? $"{low},{high}" : $"{high},{low}", page.List("id"));
    }

    [TestMethod]
    public async Task ARecordWithoutAValueIsSortedFirst()
    {
        var byStock = await Client.QueryAsync("Products", "$orderby=stock,name");
        var byStockDescending = await Client.QueryAsync("Products", "$orderby=stock desc,name");
        var byPrice = await QueryIfSupportedAsync(Source.SortsDecimals, "Products", "$orderby=price");
        var byPriceDescending = await QueryIfSupportedAsync(Source.SortsDecimals, "Products", "$orderby=price desc");

        Assert.AreEqual("Ball,Kite,Table,Sofa,Chair", byStock.List("name"));
        Assert.AreEqual("Chair,Sofa,Table,Ball,Kite", byStockDescending.List("name"));
        if (Source.SortsDecimals)
        {
            Assert.AreEqual("Kite,Ball,Chair,Table,Sofa", byPrice!.List("name"));
            Assert.AreEqual("Sofa,Table,Chair,Ball,Kite", byPriceDescending!.List("name"));
        }
    }

    [DataTestMethod]
    [DataRow("$top=2", "Ball,Chair")]
    [DataRow("$skip=3", "Sofa,Table")]
    [DataRow("$top=2&$skip=1", "Chair,Kite")]
    [DataRow("$top=2&$skip=10", "")]
    [DataRow("$top=0", "")]
    public async Task TopAndSkipCutAPage(string page, string expected)
    {
        var result = await Client.QueryAsync("Products", $"$orderby=name&$count=true&{page}");

        Assert.AreEqual(expected, result.List("name"));
        Assert.AreEqual(5, result.Count, "The count is the total, not the page.");
    }

    [TestMethod]
    public async Task TheCountFollowsTheFilter() =>
        Assert.AreEqual(3, (await Client.QueryAsync("Products", "$filter=category/name eq 'Furniture'&$count=true&$top=1")).Count);

    [TestMethod]
    public async Task TheCountIsLeftOutUnlessItIsAskedFor() =>
        Assert.IsNull((await Client.QueryAsync("Products", "$top=1")).Count);

    [TestMethod]
    public async Task SelectReturnsOnlyWhatItNames()
    {
        var record = (await Client.QueryAsync("Products", "$select=name,price&$filter=name eq 'Chair'")).Items.Single();

        CollectionAssert.AreEquivalent(new[] { "$type", "name", "price" }, record.Properties().Select(property => property.Name).ToArray());
    }

    [TestMethod]
    public async Task ExpandFollowsALookup()
    {
        var record = (await Client.QueryAsync("Products", "$expand=category&$filter=name eq 'Chair'")).Items.Single();

        Assert.AreEqual("Furniture", record["category"]!.Value<string>("name"));
        Assert.AreEqual(50m, record.Value<decimal>("price"));
    }

    [TestMethod]
    public async Task ExpandFollowsRelatedRecordsWithOptionsOfItsOwn()
    {
        var order = (await Client.QueryAsync("Orders", "$expand=orderlines($select=name;$filter=quantity gt 1;$orderby=quantity)")).Items.Single();

        Assert.AreEqual("Line 2,Line 3", string.Join(",", order["orderlines"]!.Select(line => line.Value<string>("name"))));
    }

    [TestMethod]
    public async Task ExpandFollowsSeveralLevels()
    {
        var garden = (await Client.QueryAsync("Categories", "$filter=name eq 'Garden'&$expand=parent($expand=products($top=2;$orderby=name))")).Items.Single();

        Assert.AreEqual("Chair,Sofa", string.Join(",", garden["parent"]!["products"]!.Select(product => product.Value<string>("name"))));
    }

    [TestMethod]
    public async Task ExpandTakesTheFirstRecordsOnTwoLevels()
    {
        var expand = "$expand=categories($top=1;$orderby=name;$expand=products($top=1;$orderby=name))";

        var response = await Client.GetAsync($"Categories?$filter=name eq 'Furniture'&{expand}");

        if (Source.TakesFirstRecordsOnTwoLevels)
            Assert.AreEqual("Garden", response.Require(HttpStatusCode.OK)["items"]!.Single()["categories"]!.Single().Value<string>("name"));
        else
            Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
    }

    [TestMethod]
    public async Task ApplySumsPerGroup()
    {
        var page = await QueryIfSupportedAsync(Source.SumsDecimals, "Products",
            "$apply=filter(price ne null)/groupby((categoryid),aggregate(price with sum as total,$count as products))");
        if (page == null)
            return;

        Assert.AreEqual("1 costs 5,3 costs 1100.5", string.Join(",", page.Items
            .OrderBy(item => item.Value<int>("products"))
            .Select(item => string.Create(CultureInfo.InvariantCulture, $"{item["products"]} costs {item.Value<decimal>("total"):0.#}"))));
    }

    [TestMethod]
    public async Task ApplySortsByASum()
    {
        var page = await QueryIfSupportedAsync(Source.SortsDecimals, "Products",
            "$apply=filter(price ne null)/groupby((categoryid),aggregate(price with sum as total,$count as products))&$orderby=total");

        if (page != null)
            Assert.AreEqual("1,3", page.List("products"));
    }

    [DataTestMethod]
    [DataRow("min", 50)]
    [DataRow("max", 900)]
    [DataRow("average", 366.8333)]
    public async Task ApplyCalculatesWithDecimals(string method, double expected)
    {
        var supported = method == "average" ? Source.SumsDecimals : Source.SortsDecimals;
        if (await QueryIfSupportedAsync(supported, "Products", $"$apply=filter(category/name eq 'Furniture')/aggregate(price with {method} as result)") is { } page)
            Assert.AreEqual(expected, page.Items.Single().Value<double>("result"), 0.001);
    }

    [TestMethod]
    public async Task ApplySumsWholeNumbersPerGroup()
    {
        var page = await Client.QueryAsync("Products",
            "$apply=filter(stock ne null)/groupby((categoryid),aggregate(stock with sum as total,$count as products))");

        Assert.AreEqual("12", page.List("total"));
        Assert.AreEqual("3", page.List("products"));
    }
}
