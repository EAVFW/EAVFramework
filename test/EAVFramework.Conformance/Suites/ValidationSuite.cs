using System.Net;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// The rules of the manifest. A missing value is refused before anything is saved; a value that does not fit
/// its column, or is taken, is refused by the database.
/// </summary>
public abstract class ValidationSuite(DataSource source) : ConformanceSuite(source)
{
    protected override void Customize(IEAVFrameworkBuilder builder) => builder.AddRequired();

    [TestMethod]
    public async Task ANewRecordNeedsItsRequiredAttributes()
    {
        var code = Unique("missing");

        var response = await Client.PostAsync("Products", new { code });

        Assert.AreEqual(HttpStatusCode.Conflict, response.Status, response.Body);
        CollectionAssert.AreEqual(new[] { "err-required" }, response.ErrorCodes);
        Assert.AreEqual(0, await CountAsync(code));
    }

    [TestMethod]
    public async Task ARequiredAttributeCannotBeCleared()
    {
        var id = await Client.CreateAsync("Products", new { name = "Lamp", price = 10 });

        var response = await Client.PatchAsync("Products", id, new { name = (string?)null, price = 20 });

        Assert.AreEqual(HttpStatusCode.Conflict, response.Status, response.Body);
        CollectionAssert.AreEqual(new[] { "err-required" }, response.ErrorCodes);
        var record = await Client.ReadAsync("Products", id);
        Assert.AreEqual("Lamp", record.Value<string>("name"));
        Assert.AreEqual(10m, record.Value<decimal>("price"));
    }

    [TestMethod]
    public async Task AnEmptyTextIsAValue() =>
        await Client.CreateAsync("Products", new { name = "" });

    [TestMethod]
    public async Task ARelatedRecordNeedsItsRequiredAttributesToo()
    {
        var category = Unique("category");

        var response = await Client.PostAsync("Categories", new { name = category, products = new[] { new { price = 1 } } });

        Assert.AreEqual(HttpStatusCode.Conflict, response.Status, response.Body);
        Assert.AreEqual(0, (await Client.QueryAsync("Categories", $"$filter=name eq '{category}'")).Items.Count);
    }

    [DataTestMethod]
    [DataRow(40, HttpStatusCode.OK)]
    [DataRow(41, HttpStatusCode.InternalServerError)]
    public async Task ATextFitsTheLengthOfTheManifest(int length, HttpStatusCode expected)
    {
        var code = Unique("length");

        var response = await Client.PostAsync("Products", new { name = new string('å', length), code });

        Assert.AreEqual(expected, response.Status, response.Body);
        Assert.AreEqual(expected == HttpStatusCode.OK ? 1 : 0, await CountAsync(code));
    }

    [DataTestMethod]
    [DataRow("name", 255)]
    [DataRow("text", 100)]
    [DataRow("sqllength", 30)]
    [DataRow("sqllengthonly", 100)]
    [DataRow("sqltype", 20)]
    public async Task ATextHasTheLengthOfItsColumn(string attribute, int length)
    {
        var fits = await Client.PostAsync("Labels", new JObject { [attribute] = new string('å', length) });
        var tooLong = await Client.PostAsync("Labels", new JObject { [attribute] = new string('å', length + 1) });

        Assert.AreEqual(HttpStatusCode.OK, fits.Status, fits.Body);
        Assert.AreEqual(HttpStatusCode.InternalServerError, tooLong.Status);
    }

    [TestMethod]
    public async Task ATextWithoutALimitMayBeLong() =>
        await Client.CreateAsync("Labels", new { memo = new string('å', 5000), sqlmax = new string('å', 5000) });

    [TestMethod]
    public async Task ADecimalHasThePrecisionOfItsColumn()
    {
        var id = await Client.CreateAsync("Labels", new { weight = "9999.985" });
        var tooLarge = await Client.PostAsync("Labels", new { weight = "9999.995" });

        Assert.AreEqual(9999.99m, (await Client.ReadAsync("Labels", id)).Value<decimal>("weight"));
        Assert.AreEqual(HttpStatusCode.InternalServerError, tooLarge.Status);
    }

    [TestMethod]
    public async Task ATooLongChangeIsRefused()
    {
        var id = await Client.CreateAsync("Products", new { name = "Lamp" });

        var response = await Client.PatchAsync("Products", id, new { name = new string('x', 41) });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        Assert.AreEqual("Lamp", (await Client.ReadAsync("Products", id)).Value<string>("name"));
    }

    [TestMethod]
    public async Task AKeyOfTheManifestIsUnique()
    {
        var code = Unique("Key");
        await Client.CreateAsync("Products", new { name = "First", code });

        var same = await Client.PostAsync("Products", new { name = "Second", code });
        var otherCase = await Client.PostAsync("Products", new { name = "Third", code = code.ToUpperInvariant() });

        Assert.AreEqual(HttpStatusCode.InternalServerError, same.Status);
        Assert.AreEqual(HttpStatusCode.InternalServerError, otherCase.Status, "A key is compared without regard to case.");
        Assert.AreEqual(1, await CountAsync(code));
    }

    [TestMethod]
    public async Task AKeyWithoutAValueIsNotCompared()
    {
        await Client.CreateAsync("Products", new { name = "First without a code" });
        await Client.CreateAsync("Products", new { name = "Second without a code" });
    }

    [TestMethod]
    public async Task TheDatabaseRefusesAMissingValueWhenServerCodeSkipsTheRules()
    {
        await App.WithContextAsync(async context =>
        {
            context.Context.Add("Products", new JObject { ["code"] = Unique("raw") });

            await Assert.ThrowsExceptionAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => context.Context.SaveChangesAsync());
        });
    }

    private async Task<int> CountAsync(string code) =>
        (await Client.QueryAsync("Products", $"$filter=code eq '{code}'")).Items.Count;
}
