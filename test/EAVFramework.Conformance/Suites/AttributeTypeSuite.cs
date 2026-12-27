using System.Globalization;
using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Every attribute type of the manifest is written and read back unchanged.</summary>
public abstract class AttributeTypeSuite(DataSource source) : ConformanceSuite(source)
{
    [DataTestMethod]
    [DataRow("text", "Blåbærgrød, smørrebrød & 日本語 🚲")]
    [DataRow("text", "  spaces around  ")]
    [DataRow("text", "")]
    [DataRow("longtext", "Line 1\nLine 2\r\n\tLine 3")]
    [DataRow("integer", int.MinValue)]
    [DataRow("integer", int.MaxValue)]
    [DataRow("boolean", true)]
    [DataRow("boolean", false)]
    [DataRow("time", "23:59:58")]
    [DataRow("time", "00:00:00")]
    [DataRow("reference", "0f8fad5b-d9cb-469f-a165-70867728950e")]
    [DataRow("color", 2)]
    public async Task AValueIsReadAsItWasWritten(string attribute, object value)
    {
        var record = await RoundTripAsync(attribute, JToken.FromObject(value));

        Assert.AreEqual(JToken.FromObject(value).ToString(), record[attribute]?.ToString());
    }

    [TestMethod]
    public async Task ATimeKeepsItsFractionOfASecond()
    {
        var written = TimeSpan.Parse("23:59:58.1234567", CultureInfo.InvariantCulture);

        var record = await RoundTripAsync("time", written.ToString());

        var answer = TimeSpan.Parse(record.Value<string>("time")!, CultureInfo.InvariantCulture);
        Assert.IsTrue((answer - written).Duration() < Source.SmallestTimeStep, $"{written} came back as {answer}.");
    }

    [DataTestMethod]
    [DataRow("time eq duration'PT12H'", "noon")]
    [DataRow("time lt duration'PT12H'", "morning")]
    [DataRow("time ge duration'PT12H'", "noon,evening")]
    public async Task ATimeIsComparedAndSorted(string filter, string expected)
    {
        var text = Unique("times");
        foreach (var (name, time) in new[] { ("evening", "18:30:00"), ("morning", "09:00:00"), ("noon", "12:00:00") })
            await Client.CreateAsync("Samples", new { name, text, time });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and {filter}&$orderby=time");

        Assert.AreEqual(expected, page.List("name"));
    }

    [DataTestMethod]
    [DataRow("24:00:00")]
    [DataRow("-01:00:00")]
    public async Task ATimeOutsideADayIsRefused(string time)
    {
        var response = await Client.PostAsync("Samples", new { name = "Time", time });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
    }

    [TestMethod]
    public async Task MinusZeroKeepsItsSignUnlessTheSourceHasNone()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Zero", number = -0.0 });

        var response = await Client.GetAsync($"Samples?$filter=id eq {id}&$select=number");

        StringAssert.Contains(response.Body, Source.KeepsMinusZero ? "\"number\":-0" : "\"number\":0");
    }

    [DataTestMethod]
    [DataRow(0.1)]
    [DataRow(-1234567.125)]
    [DataRow(1.7976931348623157E+300)]
    [DataRow(5E-300)]
    public async Task ANumberKeepsItsPrecision(double value)
    {
        var id = await Client.CreateAsync("Samples", new { name = "Number", number = value });

        var body = (await Client.GetAsync($"Samples/records/{id}?$select=number")).Body;

        Assert.AreEqual(value, JObject.Parse(body)["value"]!.Value<double>("number"));
    }

    [DataTestMethod]
    [DataRow("12.3456")]
    [DataRow("0")]
    [DataRow("-0.0001")]
    [DataRow("99999999999999.9999")]
    [DataRow("-99999999999999.9999")]
    public async Task ADecimalIsExact(string value)
    {
        // Sent as text, because a number in JSON is read as a double.
        var record = await RoundTripAsync("decimal", value);

        Assert.AreEqual(decimal.Parse(value, CultureInfo.InvariantCulture), record.Value<decimal>("decimal"));
    }

    [TestMethod]
    public async Task ADecimalHasTheScaleOfTheManifest()
    {
        var record = await RoundTripAsync("precise", "1.2345678901");

        Assert.AreEqual(Source.KeepsMoreThanFourDecimals ? 1.2345678901m : 1.2346m, record.Value<decimal>("precise"));
    }

    [TestMethod]
    public async Task DecimalsAreComparedAndSortedByValue()
    {
        var text = Unique("decimals");
        foreach (var value in new[] { 9.5m, 10m, -3m, 100.25m })
            await Client.CreateAsync("Samples", new { name = "Decimal", text, @decimal = value });

        var filter = $"$filter=text eq '{text}' and decimal gt -4 and decimal lt 100";
        var page = await Client.QueryAsync("Samples", filter);
        var sorted = await QueryIfSupportedAsync(Source.SortsDecimals, "Samples", $"{filter}&$orderby=decimal");

        CollectionAssert.AreEquivalent(new[] { -3m, 9.5m, 10m }, page.Items.Select(item => item.Value<decimal>("decimal")).ToArray());
        if (sorted != null)
            CollectionAssert.AreEqual(new[] { -3m, 9.5m, 10m }, sorted.Items.Select(item => item.Value<decimal>("decimal")).ToArray());
    }

    [TestMethod]
    public async Task ADecimalIsAnsweredWithAllItsDecimalsUnlessTheSourceKeepsText()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Decimal", @decimal = 1.5m });

        var body = (await Client.GetAsync($"Samples/records/{id}?$select=decimal")).Body;

        StringAssert.Matches(body, new($"\"decimal\":\\s*{(Source.WritesAllDecimals ? "1.5000" : "1.5")}\\b"));
    }

    [TestMethod]
    public async Task AWholeNumberIsFoundAsADecimalUnlessTheSourceKeepsText()
    {
        var text = Unique("whole");
        await Client.CreateAsync("Samples", new { name = "Whole", text, integer = 10 });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and cast(integer,Edm.Decimal) eq 10");

        Assert.AreEqual(Source.FindsAWholeNumberAsADecimal ? 1 : 0, page.Items.Count);
    }

    [TestMethod]
    public async Task ADecimalIsRoundedToTheScaleOfTheManifest()
    {
        var record = await RoundTripAsync("decimal", new JValue(1.23456789m));

        Assert.AreEqual(1.2346m, record.Value<decimal>("decimal"));
    }

    [TestMethod]
    public async Task ADecimalOutsideThePrecisionOfTheManifestIsRefused()
    {
        var response = await Client.PostAsync("Samples", new { name = "Too large", @decimal = 100000000000000m });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
    }

    [DataTestMethod]
    [DataRow("round(decimal) eq 3", "2.5000|3.4999")]
    [DataRow("round(decimal) eq -3", "-2.5000|-3.4999")]
    [DataRow("floor(decimal) eq 2", "2.5000")]
    [DataRow("floor(decimal) eq -4", "-3.4999")]
    [DataRow("ceiling(decimal) eq 4", "3.4999|4.0000")]
    [DataRow("ceiling(decimal) eq -2", "-2.5000")]
    [DataRow("cast(decimal,Edm.Int32) eq 3", "3.4999")]
    [DataRow("cast(decimal,Edm.Int32) eq -2", "-2.5000")]
    public async Task ADecimalIsRoundedInAFilter(string filter, string expected)
    {
        var text = Unique("rounding");
        foreach (var value in new[] { 2.5m, 3.4999m, 4m, -2.5m, -3.4999m })
            await Client.CreateAsync("Samples", new { name = "Decimal", text, @decimal = value });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and {filter}");

        CollectionAssert.AreEquivalent(expected.Split('|'),
            page.Items.Select(item => item.Value<decimal>("decimal").ToString("0.0000", CultureInfo.InvariantCulture)).ToArray());
    }

    [DataTestMethod]
    [DataRow("round(number) eq 3", "2.5|3.4999")]
    [DataRow("round(number) eq -3", "-2.5|-3.4999")]
    [DataRow("floor(number) eq 2", "2.5")]
    [DataRow("ceiling(number) eq 4", "3.4999|4")]
    [DataRow("cast(number,Edm.Int32) eq 3", "3.4999")]
    [DataRow("cast(number,Edm.Int32) eq -2", "-2.5")]
    public async Task ANumberIsRoundedInAFilter(string filter, string expected)
    {
        var text = Unique("rounding");
        foreach (var number in new[] { 2.5, 3.4999, 4, -2.5, -3.4999 })
            await Client.CreateAsync("Samples", new { name = "Number", text, number });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and {filter}");

        CollectionAssert.AreEquivalent(expected.Split('|'),
            page.Items.Select(item => item.Value<double>("number").ToString(CultureInfo.InvariantCulture)).ToArray());
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(100_000)]
    public async Task BinaryIsReadAsItWasWritten(int length)
    {
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes);

        var record = await RoundTripAsync("binary", Convert.ToBase64String(bytes));

        Assert.AreEqual(Convert.ToBase64String(bytes), record.Value<string>("binary"));
    }

    [TestMethod]
    public async Task ALongTextHasNoLimit()
    {
        var text = string.Concat(Enumerable.Repeat("Rødgrød med fløde. ", 60_000));

        var record = await RoundTripAsync("longtext", text);

        Assert.AreEqual(text, record.Value<string>("longtext"));
    }

    [TestMethod]
    public async Task ATextLongerThanItsColumnIsRefused()
    {
        var response = await Client.PostAsync("Samples", new { name = "Too long", text = new string('x', 51) });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
    }

    [TestMethod]
    public async Task ChoicesAreRecordsOfTheirOwn()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Tagged", sampletags = new[] { new { sampletag = 10 }, new { sampletag = 30 } } });

        var record = await Client.ReadAsync("Samples", id, "$expand=sampletags($orderby=sampletag)");

        Assert.AreEqual("10,30", string.Join(",", record["sampletags"]!.Select(tag => tag["sampletag"])));
    }

    [TestMethod]
    public async Task AValueThatWasNotGivenIsLeftOut()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Empty" });

        var record = await Client.ReadAsync("Samples", id);

        CollectionAssert.AreEquivalent(new[] { "$type", "id", "name" }, record.Properties().Select(property => property.Name).ToArray());
    }

    private async Task<JObject> RoundTripAsync(string attribute, JToken value)
    {
        var id = await Client.CreateAsync("Samples", new JObject { ["name"] = attribute, [attribute] = value });
        return await Client.ReadAsync("Samples", id);
    }
}
