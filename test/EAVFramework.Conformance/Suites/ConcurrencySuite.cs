using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>The row version tells whether a record changed since it was read.</summary>
public abstract class ConcurrencySuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task TheRowVersionChangesWithEverySave()
    {
        var id = await Client.CreateAsync("Orders", new { name = "Versioned" });
        var created = await RowVersionAsync("Orders", id);
        await Client.UpdateAsync("Orders", id, new { name = "Changed" });
        var changed = await RowVersionAsync("Orders", id);

        Assert.IsTrue(Convert.FromBase64String(created).Length > 0);
        Assert.AreNotEqual(created, changed);
        Assert.AreEqual(changed, await RowVersionAsync("Orders", id));
    }

    [TestMethod]
    public async Task ANestedRecordWithTheCurrentRowVersionIsChanged()
    {
        var (line, order) = await CreateLineAsync();

        await Client.UpdateAsync("OrderLines", line, new { orderid = order, order = new { id = order, rowversion = await RowVersionAsync("Orders", order), name = "New" } });

        Assert.AreEqual("New", (await Client.ReadAsync("Orders", order)).Value<string>("name"));
    }

    [TestMethod]
    public async Task ALineIsDeletedWithItsCurrentRowVersionOnly()
    {
        var (line, order) = await CreateLineAsync();
        var stale = await RowVersionAsync("OrderLines", line);
        await Client.UpdateAsync("OrderLines", line, new { quantity = 2 });

        var refused = await Client.PatchAsync("Orders", order, new JObject { ["orderlines@deleted"] = new JArray($"{line}@{stale}") });
        var kept = await Client.ReadAsync("OrderLines", line);
        await Client.UpdateAsync("Orders", order, new JObject { ["orderlines@deleted"] = new JArray($"{line}@{kept["rowversion"]}") });

        Assert.AreEqual(HttpStatusCode.InternalServerError, refused.Status);
        Assert.AreEqual("DbUpdateConcurrencyException", refused.Json.Value<string>("exception"));
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client.GetAsync($"OrderLines/records/{line}")).Status);
    }

    [TestMethod]
    public async Task ServerCodeCannotOverwriteAChangeItHasNotSeen()
    {
        var id = await Client.CreateAsync("Orders", new { name = "Original" });

        await App.WithContextAsync(async context =>
        {
            var entry = await context.FindAsync("Orders", id);
            await Client.UpdateAsync("Orders", id, new { name = "First" });
            entry.CurrentValues["Name"] = "Second";

            await Assert.ThrowsExceptionAsync<Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException>(
                () => context.SaveChangesAsync(TestUser.Administrator.ToPrincipal()).AsTask());
        });

        Assert.AreEqual("First", (await Client.ReadAsync("Orders", id)).Value<string>("name"));
    }

    [TestMethod]
    public async Task SqlOutsideASaveRenewsTheRowVersionOnlyWhenTheSourceDoes()
    {
        var id = await Client.CreateAsync("Orders", new { name = "Order" });
        var before = await RowVersionAsync("Orders", id);

        await App.WithContextAsync(async context =>
        {
            var table = context.Context.Model.FindEntityType(context.GetEntityType("Orders"))!;
            var orders = context.GetContextService<ISqlGenerationHelper>().DelimitIdentifier(table.GetTableName()!, table.GetSchema());
            Assert.AreEqual(1, await context.Context.Database.ExecuteSqlRawAsync($"UPDATE {orders} SET \"Name\" = 'Changed' WHERE \"Id\" = {{0}}", id));
        });

        Assert.AreEqual(Source.RenewsRowVersionsItself, before != await RowVersionAsync("Orders", id));
    }

    private async Task<(Guid Line, Guid Order)> CreateLineAsync()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Old", orderlines = new[] { new { name = "Line", quantity = 1 } } });
        var line = (await Client.QueryAsync("OrderLines", $"$filter=orderid eq {order}")).Items.Single();
        return ((Guid)line["id"]!, order);
    }

    private async Task<string> RowVersionAsync(string collection, Guid id) =>
        (await Client.ReadAsync(collection, id)).Value<string>("rowversion")!;
}
