using System.Globalization;
using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Manifests;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// An attribute gets another type in the next version of a manifest, while there are records. The values become what SQL
/// Server makes of them, a value that does not fit stops the upgrade, and then nothing has changed.
/// </summary>
public abstract class AttributeTypeChangeSuite(DataSource source) : DataSourceSuite(source)
{
    private const string Id = "6f9619ff-8b86-d011-b42d-00c04fc964ff";

    private static readonly JToken Decimal = "decimal";
    private static readonly JToken Text = JToken.FromObject(new { type = "text", maxLength = 100 });

    private static readonly Conversion[] Conversions =
    [
        new("IntegerToDecimal", "integer", Decimal, [1, 10, -3], [1m, 10m, -3m], "10"),
        new("IntegerToNumber", "integer", "number", [1, 10, -3], [1d, 10d, -3d], "10"),
        new("IntegerToText", "integer", Text, [1, 20, -3], ["1", "20", "-3"], "'20'"),
        new("IntegerToBoolean", "integer", "boolean", [0, 1, 5], [false, true, true], "true"),
        new("DecimalToInteger", Decimal, "integer", [2.5, 3.9, -2.5], [2, 3, -2], "3"),
        new("DecimalToNumber", Decimal, "number", [2.5, 3.9, -2.5], [2.5d, 3.9d, -2.5d], "3.9"),
        new("DecimalToText", Decimal, Text, [1, 20.5, -0.25], ["1.0000", "20.5000", "-0.2500"], "'20.5000'"),
        new("NumberToInteger", "number", "integer", [2.5, 3.9, -2.5], [2, 3, -2], "3"),
        new("NumberToDecimal", "number", Decimal, [1.00005, 123456789.5, -0.00001], [1.0001m, 123456789.5m, 0m], "123456789.5"),
        new("BooleanToInteger", "boolean", "integer", [true, false, true], [1, 0, 1], "0"),
        new("BooleanToText", "boolean", Text, [true, false, true], ["1", "0", "1"], "'0'"),
        new("GuidToText", "guid", Text, [Id, Id, Id], [Id.ToUpperInvariant(), Id.ToUpperInvariant(), Id.ToUpperInvariant()], $"'{Id.ToUpperInvariant()}'"),
        new("TextToGuid", Text, "guid", [Id, Id.ToUpperInvariant(), null], [Id, Id, null], Id)
    ];

    [TestMethod]
    public async Task TheValuesAreConverted()
    {
        var database = await CreateDatabaseAsync("_values");
        var before = Manifest("1.0.0", Conversions.Select(conversion => (conversion.Name, conversion.From)));
        var after = Manifest("2.0.0", Conversions.Select(conversion => (conversion.Name, conversion.To)));
        await using (var first = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(before)]))
        {
            for (var row = 0; row < 3; row++)
            {
                var record = new JObject { ["name"] = $"{row}" };
                foreach (var conversion in Conversions)
                    record[conversion.Name.ToLowerInvariant()] = conversion.Before[row] is { } value ? JToken.FromObject(value) : null;
                await first.ClientFor(TestUser.Administrator).CreateAsync("Things", record);
            }
            await first.ClientFor(TestUser.Administrator).CreateAsync("Things", new { name = "3" });
        }

        await using var app = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(after), await ManifestFile.EnrichAsync(before)]);
        var client = app.ClientFor(TestUser.Administrator);
        var records = await client.QueryAsync("Things", "$orderby=name");

        var differences = new List<string>();
        foreach (var conversion in Conversions)
        {
            var name = conversion.Name.ToLowerInvariant();
            Compare($"{name} is", conversion.After.Append(null), records.Items.Select(record => record[name]));

            var wanted = conversion.After[conversion.After.Length - 2]!;
            var found = await client.GetAsync($"Things?$orderby=name&$filter={Uri.EscapeDataString($"{name} eq {conversion.Filter}")}");
            Compare($"{name} eq {conversion.Filter} finds", conversion.After.Where(wanted.Equals),
                found.Status == HttpStatusCode.OK ? JToken.Parse(found.Body)["items"]!.Select(record => record[name]) : [found.ToString()]);
        }
        Assert.AreEqual("", string.Join(Environment.NewLine, differences));

        void Compare(string what, IEnumerable<object?> expected, IEnumerable<JToken?> actual)
        {
            var (wanted, got) = (Write(expected), Write(actual));
            if (wanted != got)
                differences.Add($"{what} {got}, not {wanted}");
        }

        static string Write(IEnumerable<object?> values) => string.Join(", ", values.Select(WriteValue));
    }

    [DataTestMethod]
    [DataRow(0.00015, "0.0001", null)]
    [DataRow(0.11555, "0.1155", "0.1156")]
    [DataRow(-0.11555, "-0.1155", "-0.1156")]
    [DataRow(0.00035, "0.0003", null)]
    [DataRow(4733.53645, "4733.5364", null)]
    [DataRow(123456789.12345, "123456789.1234", null)]
    [DataRow(98974759151944.7, "98974759151944.7031", "98974759151944.7")]
    [DataRow(0.03125, "0.0313", "0.0313")]
    public async Task ANumberIsRoundedToADecimalByItsExactValueUnlessTheSourceHasFifteenDigits(double value, string expected, string? withFifteenDigits)
    {
        var converted = await UpgradeAsync($"_number{value.ToString(CultureInfo.InvariantCulture)}", "number", "decimal", value);

        // Where nothing is given, the answer with 15 digits depends on the version of the source.
        if (!Source.RoundsTheExactNumber)
            expected = withFifteenDigits ?? WriteValue(converted);
        Assert.AreEqual(expected, WriteValue(converted));
    }

    [DataTestMethod]
    [DataRow("6f9619ff8b86d011b42d00c04fc964ff", nameof(DataSource.ConvertsIdsWithoutHyphens))]
    [DataRow($"{{{Id}}}", nameof(DataSource.ConvertsIdsInBraces))]
    [DataRow($"{Id} and more", nameof(DataSource.CutsAfterAnId))]
    public async Task ATextInAnotherFormBecomesAnIdWhenTheSourceReadsIt(string text, string property)
    {
        var accepted = (bool)typeof(DataSource).GetProperty(property)!.GetValue(Source)!;

        await AssertUpgradeAsync(accepted, $"_id{property}", "{'type':'text','maxLength':100}", "guid", text, Id);
    }

    [TestMethod]
    public async Task SpacesAtTheEndAreCutWhenATextGetsShorterUnlessTheSourceStops() => await AssertUpgradeAsync(
        Source.CutsSpacesWhenATextGetsShorter, "_spaces", "{'type':'text','maxLength':20}", "{'type':'text','maxLength':5}", "Ann       ", "Ann  ");

    [DataTestMethod]
    [DataRow("number", "integer", 3000000000d)]
    [DataRow("integer", "{'type':'decimal','sql':{'precision':5,'scale':2}}", 100000)]
    [DataRow("number", "{'type':'decimal','sql':{'precision':5,'scale':2}}", 100000d)]
    [DataRow("guid", "{'type':'text','maxLength':20}", Id)]
    [DataRow("text", "guid", "twelve")]
    [DataRow("{'type':'text','maxLength':20}", "{'type':'text','maxLength':5}", "too long")]
    public async Task AValueThatDoesNotFitStopsTheUpgrade(string from, string to, object value)
    {
        var database = await CreateDatabaseAsync($"_{Math.Abs(HashCode.Combine(from, to))}");
        var before = Manifest("1.0.0", [("Value", ReadType(from))]);
        await using (var first = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(before)]))
            await first.ClientFor(TestUser.Administrator).CreateAsync("Things", new { name = "Bat", value });

        await AssertRefusedAsync(database, before, Manifest("2.0.0", [("Value", ReadType(to))]));

        await using var again = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(before)]);
        var record = (await again.ClientFor(TestUser.Administrator).QueryAsync("Things")).Items.Single();
        Assert.AreEqual(WriteValue(value), WriteValue(record["value"]));
    }

    [DataTestMethod]
    [DataRow("text", "integer", "12")]
    [DataRow("text", "datetime", "2024-06-01")]
    [DataRow("datetime", "text", "2024-06-01T12:00:00Z")]
    [DataRow("number", "text", 1234567.5)]
    [DataRow("decimal", "boolean", 1)]
    public async Task OtherTypesAreRefusedByName(string from, string to, object value)
    {
        var database = await CreateDatabaseAsync($"_{from}{to}");
        var before = Manifest("1.0.0", [("Value", from)]);
        var after = Manifest("2.0.0", [("Value", to), ("Added", "integer")]);
        await using (var first = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(before)]))
            await first.ClientFor(TestUser.Administrator).CreateAsync("Things", new { name = "Bat", value });

        if (Source.ConvertsAnyType)
        {
            await using var converted = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(after), await ManifestFile.EnrichAsync(before)]);
            Assert.AreEqual(1, (await converted.ClientFor(TestUser.Administrator).QueryAsync("Things", "$filter=value ne null")).Items.Count);
            return;
        }

        var message = await AssertRefusedAsync(database, before, after);
        StringAssert.Contains(message, "Things");
        StringAssert.Contains(message, "Value");
    }

    /// <summary>Checks what a value becomes, or that it stops the upgrade when the source does not accept it.</summary>
    private async Task AssertUpgradeAsync(bool accepted, string database, string from, string to, object value, object expected)
    {
        try
        {
            Assert.AreEqual(WriteValue(expected), WriteValue(await UpgradeAsync(database, from, to, value)));
        }
        catch (System.Data.Common.DbException exception)
        {
            Assert.IsFalse(accepted, exception.Message);
            return;
        }

        Assert.IsTrue(accepted, "The upgrade should stop.");
    }

    /// <summary>Gives the attribute of a record another type, and returns its value.</summary>
    private async Task<JToken?> UpgradeAsync(string name, string from, string to, object value)
    {
        var database = await CreateDatabaseAsync(name);
        var before = await ManifestFile.EnrichAsync(Manifest("1.0.0", [("Value", ReadType(from))]));
        var after = await ManifestFile.EnrichAsync(Manifest("2.0.0", [("Value", ReadType(to))]));
        await using (var first = await EavApp.StartAsync(database, [before]))
            await first.ClientFor(TestUser.Administrator).CreateAsync("Things", new { name = "Bat", value });

        await using var app = await EavApp.StartAsync(database, [after, before]);
        return (await app.ClientFor(TestUser.Administrator).QueryAsync("Things")).Items.Single()["value"];
    }

    private static async Task<string> AssertRefusedAsync(TestDatabase database, JToken before, JToken after)
    {
        try
        {
            await using var app = await EavApp.StartAsync(database, [await ManifestFile.EnrichAsync(after), await ManifestFile.EnrichAsync(before)]);
        }
        catch (Exception exception) when (exception is System.Data.Common.DbException or NotSupportedException)
        {
            return exception.Message;
        }

        throw new AssertFailedException("The upgrade should be refused.");
    }

    /// <summary>A value as JSON, where 10, 10.0 and 10.0000 are the same number.</summary>
    private static string WriteValue(object? value)
    {
        var token = value as JToken ?? (value == null ? JValue.CreateNull() : JToken.FromObject(value));
        return token.Type is JTokenType.Integer or JTokenType.Float
            ? token.Value<decimal>().ToString("0.############", CultureInfo.InvariantCulture)
            : token.ToString(Formatting.None);
    }

    private static JToken ReadType(string type) => type.StartsWith('{') ? JToken.Parse(type) : type;

    private static JObject Manifest(string version, IEnumerable<(string Name, JToken Type)> attributes)
    {
        var all = new JObject
        {
            ["Name"] = JObject.Parse("{'isPrimaryField':true,'type':{'type':'text','maxLength':100}}")
        };
        foreach (var (name, type) in attributes)
            all[name] = new JObject { ["type"] = type.DeepClone() };

        return new JObject
        {
            ["version"] = version,
            ["entities"] = new JObject { ["Thing"] = new JObject { ["pluralName"] = "Things", ["attributes"] = all } }
        };
    }

    /// <param name="Filter">The second value after the conversion, as a filter writes it.</param>
    private sealed record Conversion(string Name, JToken From, JToken To, object?[] Before, object?[] After, string Filter);
}
