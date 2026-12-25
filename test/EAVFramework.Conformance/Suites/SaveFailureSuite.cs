using System.Net;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>An app can have the reasons for which a database refuses a save answered with an error code.</summary>
public abstract class SaveFailureSuite(DataSource source) : ConformanceSuite(source)
{
    protected override void Customize(IEAVFrameworkBuilder builder) =>
        builder.Services.Configure<EAVFrameworkOptions>(options => options.Endpoints.AnswerSaveFailures = true);

    [TestMethod]
    public async Task AValueOfAKeyThatIsTaken()
    {
        var code = Unique("taken");
        await Client.CreateAsync("Products", new { name = "First", code });
        var second = await Client.CreateAsync("Products", new { name = "Second" });

        AssertRefused("err-duplicate-key", await Client.PostAsync("Products", new { name = "Third", code }));
        AssertRefused("err-duplicate-key", await Client.PatchAsync("Products", second, new { code }));
    }

    [TestMethod]
    public async Task AnIdThatIsTaken()
    {
        var id = await Client.CreateAsync("Categories", new { name = "First" });

        AssertRefused("err-duplicate-key", await Client.PostAsync("Categories", new { id, name = "Second" }));
    }

    [TestMethod]
    public async Task ALookupToARecordThatIsNotThere()
    {
        var product = await Client.CreateAsync("Products", new { name = "Lamp" });

        AssertRefused("err-foreign-key", await Client.PostAsync("Products", new { name = "Dangling", categoryid = Guid.NewGuid() }));
        AssertRefused("err-foreign-key", await Client.PatchAsync("Products", product, new { categoryid = Guid.NewGuid() }));
    }

    [TestMethod]
    public async Task ARecordThatIsStillInUse()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Used", products = new[] { new { name = "Lamp" } } });

        AssertRefused("err-foreign-key", await Client.DeleteAsync("Categories", category));
    }

    [TestMethod]
    public async Task ARecordWhoseDeletionTheManifestRestricts()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Restricted" });
        await Client.CreateAsync("Labels", new { name = "Label", categoryid = category });

        AssertRefused("err-foreign-key", await Client.DeleteAsync("Categories", category));
    }

    [TestMethod]
    public async Task ARecordThatWasChangedInTheMeantime()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order", orderlines = new[] { new { name = "Line", quantity = 1 } } });
        var line = (await Client.QueryAsync("OrderLines", $"$filter=orderid eq {order}")).Items.Single();
        await Client.UpdateAsync("OrderLines", (Guid)line["id"]!, new { quantity = 2 });

        var deleted = new JObject { ["orderlines@deleted"] = new JArray($"{line["id"]}@{line["rowversion"]}") };

        AssertRefused("err-conflict", await Client.PatchAsync("Orders", order, deleted));
    }

    [TestMethod]
    public async Task OfSeveralCallersWhoChangeARecordAtOnceNoneOverwritesAnother()
    {
        var order = await Client.CreateAsync("Orders", new { name = "Order" });

        var answers = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(number => Task.Run(() => Client.PatchAsync("Orders", order, new { name = $"Caller {number}" }))));

        Assert.IsTrue(answers.Any(answer => answer.Status == HttpStatusCode.OK));
        foreach (var answer in answers.Where(answer => answer.Status != HttpStatusCode.OK))
            AssertRefused("err-conflict", answer);
    }

    [TestMethod]
    public async Task AnyOtherFailureIsStillAnException()
    {
        var answer = await Client.PostAsync("Products", new { name = new string('x', 41) });

        Assert.AreEqual(HttpStatusCode.InternalServerError, answer.Status);
        Assert.AreEqual("DbUpdateException", answer.Json.Value<string>("exception"));
    }

    private static void AssertRefused(string code, EavResponse answer)
    {
        Assert.AreEqual(HttpStatusCode.Conflict, answer.Status, answer.Body);
        CollectionAssert.AreEqual(new[] { code }, answer.ErrorCodes);
    }
}
