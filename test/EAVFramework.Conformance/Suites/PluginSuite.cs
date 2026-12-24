using System.Net;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using EAVFramework.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Plugins run around a save, and everything between the first and the last of them is one transaction.</summary>
public abstract class PluginSuite(DataSource source) : ConformanceSuite(source)
{
    // One log for all suites: every test finds its own entries by the unique name of its record.
    private static readonly StageLog Log = new();

    protected override void Customize(IEAVFrameworkBuilder builder)
    {
        builder.Services.AddSingleton(Log);
        AddStage<ValidateStagePlugin>(builder, EntityPluginExecution.PreValidate);
        AddStage<BeforeStagePlugin>(builder, EntityPluginExecution.PreOperation);
        AddStage<AfterStagePlugin>(builder, EntityPluginExecution.PostOperation);
        AddStage<CommittedStagePlugin>(builder, EntityPluginExecution.PostOperation, EntityPluginMode.Async);

        AddCreate<RenamePlugin>(builder, EntityPluginExecution.PreOperation);
        AddCreate<RefusePlugin>(builder, EntityPluginExecution.PreValidate);
        AddCreate<RefuseLatePlugin>(builder, EntityPluginExecution.PostOperation);
        AddCreate<ReadPlugin>(builder, EntityPluginExecution.PreOperation);
        AddCreate<FollowPlugin>(builder, EntityPluginExecution.PostOperation);
        AddCreate<FailPlugin>(builder, EntityPluginExecution.PostOperation);
    }

    [TestMethod]
    public async Task ThePluginsOfASaveRunInOrder()
    {
        var name = Unique("stages");

        var id = await Client.CreateAsync("Categories", new { name });
        await Client.UpdateAsync("Categories", id, new { name });
        await Client.DeleteAsync("Categories", id);

        CollectionAssert.AreEqual(
            new[] { "Create", "Update", "Delete" }
                .SelectMany(operation => new[] { "validate", "before", "after", "committed" }.Select(stage => $"{operation} {stage}"))
                .ToArray(),
            Log.For(name));
    }

    [TestMethod]
    public async Task APluginBeforeTheSaveChangesWhatIsSaved()
    {
        var id = await Client.CreateAsync("Categories", new { name = "rename me" });

        Assert.AreEqual("renamed me", (await Client.ReadAsync("Categories", id)).Value<string>("name"));
    }

    [TestMethod]
    public async Task APluginCanRefuseARecord()
    {
        var name = Unique("refuse");

        var response = await Client.PostAsync("Categories", new { name });

        Assert.AreEqual(HttpStatusCode.Conflict, response.Status, response.Body);
        CollectionAssert.AreEqual(new[] { "err-refused" }, response.ErrorCodes);
        Assert.AreEqual(0, await CountAsync("Categories", name));
    }

    [TestMethod]
    public async Task AContextCanSaveAgainAfterAPluginRefusedARecordThatWasWritten()
    {
        var refused = Unique("late");
        var saved = Unique("saved");

        await App.WithContextAsync(async context =>
        {
            context.Add("Categories", new JObject { ["name"] = refused });
            var first = await context.SaveChangesAsync(TestUser.Administrator.ToPrincipal());
            Assert.AreEqual("err-refused", first.Errors.Single().Code);

            context.Add("Categories", new JObject { ["name"] = saved });
            var second = await context.SaveChangesAsync(TestUser.Administrator.ToPrincipal());
            Assert.AreEqual(0, second.Errors.Count);
        });

        Assert.AreEqual(0, await CountAsync("Categories", refused));
        Assert.AreEqual(1, await CountAsync("Categories", saved));
    }

    [TestMethod]
    public async Task APluginAfterTheSaveAddsRecordsToTheSameSave()
    {
        var name = Unique("follow");

        await Client.CreateAsync("Categories", new { name });

        Assert.AreEqual(1, await CountAsync("Categories", name));
        Assert.AreEqual(1, await CountAsync("Orders", $"order for {name}"));
        Assert.AreEqual("Create validate, Create before, Create after, Create committed", string.Join(", ", Log.For($"order for {name}")));
    }

    /// <summary>SQLite refuses a transaction that wants to write when another one did since it began to read.</summary>
    [TestMethod]
    public async Task PluginsThatReadBeforeTheSaveDoNotGetInEachOthersWay()
    {
        var name = Unique("read");

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Client.CreateAsync("Categories", new { name }))));

        Assert.AreEqual(8, await CountAsync("Categories", name));
    }

    [TestMethod]
    public async Task NothingIsSavedWhenAPluginFailsAfterTheSave()
    {
        var name = Unique("fail");

        var response = await Client.PostAsync("Categories", new { name, products = new[] { new { name = "Related", code = name } } });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        Assert.AreEqual(0, await CountAsync("Categories", name));
        Assert.AreEqual(0, await CountAsync("Orders", $"order for {name}"));
        Assert.AreEqual(0, (await Client.QueryAsync("Products", $"$filter=code eq '{name}'")).Items.Count);
        CollectionAssert.DoesNotContain(Log.For(name), "Create committed");
    }

    private async Task<int> CountAsync(string collection, string name) =>
        (await Client.QueryAsync(collection, $"$filter=name eq '{name}'")).Items.Count;

    private static void AddCreate<TPlugin>(IEAVFrameworkBuilder builder, EntityPluginExecution execution)
        where TPlugin : class, IPlugin<DynamicContext, DynamicEntity> =>
        builder.AddPlugin<TPlugin, DynamicContext, DynamicEntity>(execution, EntityPluginOperation.Create);

    private static void AddStage<TPlugin>(IEAVFrameworkBuilder builder, EntityPluginExecution execution, EntityPluginMode mode = EntityPluginMode.Sync)
        where TPlugin : class, IPlugin<DynamicContext, DynamicEntity>
    {
        foreach (var operation in new[] { EntityPluginOperation.Create, EntityPluginOperation.Update, EntityPluginOperation.Delete })
            builder.AddPlugin<TPlugin, DynamicContext, DynamicEntity>(execution, operation, mode: mode);
    }
}
