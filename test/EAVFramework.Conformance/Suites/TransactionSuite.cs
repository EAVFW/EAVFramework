using System.Data;
using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using EAVFramework.DataSources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>One save is one transaction: either all of its records are there afterwards, or none.</summary>
public abstract class TransactionSuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task NothingIsSavedWhenOneRecordIsRefusedByTheDatabase()
    {
        var name = Unique("rollback");

        var response = await Client.PostAsync("Categories", new
        {
            name,
            products = new object[] { new { name = "Good", code = name }, new { name = "Bad", categoryid = Guid.NewGuid(), code = name } }
        });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        Assert.AreEqual(0, (await Client.QueryAsync("Categories", $"$filter=name eq '{name}'")).Items.Count);
        Assert.AreEqual(0, (await Client.QueryAsync("Products", $"$filter=code eq '{name}'")).Items.Count);
    }

    [TestMethod]
    public async Task AFailedPatchLeavesTheRecordAndItsLinesAlone()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Before", orderlines = new[] { new { name = "Line", quantity = 1 } } });

        var response = await Client.PatchAsync("Orders", order, new
        {
            name = "After",
            orderlines = new object[] { new { name = "New" }, new { name = "Dangling", productid = Guid.NewGuid() } }
        });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        var record = await Client.ReadAsync("Orders", order, "$expand=orderlines");
        Assert.AreEqual("Before", record.Value<string>("name"));
        Assert.AreEqual("Line", record["orderlines"]!.Single().Value<string>("name"));
    }

    [TestMethod]
    public async Task ServerCodeCanStopASaveBeforeItIsCommitted()
    {
        var name = Unique("stop");

        await App.WithContextAsync(async context =>
        {
            context.Add("Categories", new JObject { ["name"] = name });

            await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => context
                .SaveChangesAsync(TestUser.Administrator.ToPrincipal(), _ => throw new OperationCanceledException()).AsTask());
        });

        Assert.AreEqual(0, (await Client.QueryAsync("Categories", $"$filter=name eq '{name}'")).Items.Count);
    }

    [TestMethod]
    public async Task ASaveDoesNotWaitForAnotherOneUnlessTheSourceHasOneWriter()
    {
        var name = Unique("writers");
        Task<Guid>? other = null;

        await App.WithContextAsync(async context =>
        {
            context.Add("Categories", new JObject { ["name"] = $"{name}-1" });
            await context.SaveChangesAsync(TestUser.Administrator.ToPrincipal(), async _ =>
            {
                // On a thread of its own, because a driver may block the thread while it waits.
                other = Task.Run(() => Client.CreateAsync("Orders", new { name }));
                if (Source.HasManyWriters)
                    await other;
                else
                    Assert.AreNotSame(other, await Task.WhenAny(other, Task.Delay(TimeSpan.FromSeconds(2))));
            });
        });

        await other!;
        Assert.AreEqual(1, (await Client.QueryAsync("Orders", $"$filter=name eq '{name}'")).Items.Count);
    }

    /// <summary>Every transaction that is committed counts; the others are told that there was a conflict.</summary>
    [TestMethod]
    public async Task ASerializableTransactionDoesNotLoseAnUpdate()
    {
        var id = await Client.CreateAsync("Products", new { name = "Counter", stock = 0 });

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => TryAddOneAsync(id))));

        var saved = results.Count(failure => failure is null);
        Assert.IsTrue(saved > 0);
        Assert.IsTrue(results.All(failure => failure is null or SaveFailure.Conflict), string.Join(", ", results));
        Assert.AreEqual(saved, (await Client.ReadAsync("Products", id)).Value<int>("stock"));
    }

    private async Task<SaveFailure?> TryAddOneAsync(Guid product)
    {
        SaveFailure? failure = null;
        await App.WithContextAsync(async context =>
        {
            try
            {
                await using var transaction = await context.BeginTransactionAsync(IsolationLevel.Serializable);
                var stock = (await context.FindAsync("Products", product)).Property("Stock");
                stock.CurrentValue = (int)stock.CurrentValue! + 1;
                await context.Context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (Exception exception)
            {
                failure = context.Context.GetDataSource().Runtime.Classify(exception);
            }
        });
        return failure;
    }

    [TestMethod]
    public async Task CallersWhoSaveAtTheSameTimeDoNotLoseRecords()
    {
        var name = Unique("parallel");

        await Task.WhenAll(Enumerable.Range(1, 20).Select(number => Client.CreateAsync("Categories", new { name = $"{name}-{number:00}" })));

        Assert.AreEqual(20, (await Client.QueryAsync("Categories", $"$filter=startswith(name,'{name}')&$count=true&$top=0")).Count);
    }
}
