using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>Text is compared without regard to case, and with regard to accents; a wildcard is an ordinary character.</summary>
public abstract class TextSearchSuite(DataSource source) : ConformanceSuite(source)
{
    private static readonly string[] Names = ["apple pie", "Apple Juice", "BANANA", "100% wool", "100 wool", "snake_case", "snakeXcase", "Crème", "Æble", "ærtesuppe", "[brackets]", "back\\_slash"];

    [DataTestMethod]
    [DataRow("contains(name,'apple')", "Apple Juice|apple pie")]
    [DataRow("contains(name,'APPLE')", "Apple Juice|apple pie")]
    [DataRow("startswith(name,'aPP')", "Apple Juice|apple pie")]
    [DataRow("endswith(name,'NANA')", "BANANA")]
    [DataRow("name eq 'banana'", "BANANA")]
    [DataRow("name in ('banana')", "BANANA")]
    [DataRow("contains(tolower(name),'juice')", "Apple Juice")]
    [DataRow("toupper(name) eq 'APPLE PIE'", "apple pie")]
    [DataRow("contains(name,'100%25')", "100% wool")]
    [DataRow("contains(name,'e_c')", "snake_case")]
    [DataRow("contains(name,'[br')", "[brackets]")]
    [DataRow("contains(name,'K%5C_S')", "back\\_slash")]
    [DataRow("contains(name,'case%5C')", "")]
    [DataRow("indexof(name,'missing') eq -1 and startswith(name,'ban')", "BANANA")]
    [DataRow("name eq 'creme'", "")]
    [DataRow("contains(name,'crème')", "Crème")]
    [DataRow("startswith(name,'Æ')", "Æble|ærtesuppe", "Æble")]
    [DataRow("startswith(name,'æ')", "Æble|ærtesuppe", "ærtesuppe")]
    [DataRow("contains(name,'CRÈME')", "Crème", "")]
    [DataRow("name eq 'ÆBLE'", "Æble", "Æble")]
    [DataRow("name eq 'æble'", "Æble", "")]
    [DataRow("indexof(name,'ÈME') eq 2", "Crème", "")]
    [DataRow("indexof(name,'JUICE') eq 6", "Apple Juice")]
    [DataRow("substring(name,6) eq 'pie'", "apple pie")]
    [DataRow("concat(name,'!') eq 'BANANA!'", "BANANA")]
    [DataRow("trim(name) eq 'BANANA'", "BANANA")]
    public async Task Search(string filter, string expected, string? expectedWhenOnlyAToZ = null)
    {
        if (!Source.IgnoresCaseInAllAlphabets)
            expected = expectedWhenOnlyAToZ ?? expected;

        var category = await SeedAsync();

        var page = await Client.QueryAsync("Products", $"$filter=categoryid eq {category} and {filter}");

        CollectionAssert.AreEquivalent(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), page.Values("name"));
    }

    [TestMethod]
    [Timeout(20_000)]
    public async Task ALongTextIsSearched()
    {
        var text = Unique("long");
        var longText = string.Concat(Enumerable.Repeat("rødgrød med fløde og ", 10_000)) + "Needle";
        await Client.CreateAsync("Samples", new { name = "Long", text, longtext = longText });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and contains(longtext,'needle') and indexof(longtext,'needle') eq 210000&$select=name");

        Assert.AreEqual("Long", page.List("name"));
    }

    [TestMethod]
    public async Task TextIsSortedWithoutRegardToCase()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Sorted" });
        foreach (var name in new[] { "cherry", "Banana", "apple", "Date" })
            await Client.CreateAsync("Products", new { name, code = Unique("s"), categoryid = category });

        var page = await Client.QueryAsync("Products", $"$filter=categoryid eq {category}&$orderby=name");

        Assert.AreEqual("apple,Banana,cherry,Date", page.List("name"));
    }

    [TestMethod]
    public async Task AccentedLettersAreSortedBeforeZUnlessTheSourceSortsByNumber()
    {
        var category = await Client.CreateAsync("Categories", new { name = "Accents" });
        foreach (var name in new[] { "zebra", "éclair", "fig" })
            await Client.CreateAsync("Products", new { name, code = Unique("a"), categoryid = category });

        var page = await Client.QueryAsync("Products", $"$filter=categoryid eq {category}&$orderby=name");

        Assert.AreEqual(Source.SortsAccentsAfterZ ? "fig,zebra,éclair" : "éclair,fig,zebra", page.List("name"));
    }

    [TestMethod]
    public async Task SpacesAtTheEndCountUnlessTheSourceIgnoresThem()
    {
        var name = Unique("spaces");
        await Client.CreateAsync("Categories", new { name = $"{name}  " });

        var page = await Client.QueryAsync("Categories", $"$filter=name eq '{name}'");

        Assert.AreEqual(Source.IgnoresSpacesAtTheEnd ? 1 : 0, page.Items.Count);
    }

    [TestMethod]
    public async Task SpacesThatDoNotFitAreCutOrRefused()
    {
        var response = await Client.PostAsync("Samples", new { name = "Spaces", text = new string('x', 50) + " " });

        Assert.AreEqual(Source.CutsSpacesThatDoNotFit, response.Status == HttpStatusCode.OK, response.ToString());
    }

    [DataTestMethod]
    [DataRow("straße", "strasse")]
    [DataRow("kær", "kaer")]
    public async Task ALetterMayEqualTwo(string written, string asked)
    {
        var name = Unique(written);
        await Client.CreateAsync("Categories", new { name });

        var page = await Client.QueryAsync("Categories", $"$filter=name eq '{name.Replace(written, asked)}'");

        Assert.AreEqual(Source.SpellsLettersOut ? 1 : 0, page.Items.Count);
    }

    [TestMethod]
    public async Task TheResultOfAFunctionIsComparedWithoutRegardToCaseUnlessTheSourceHasNoRuleForIt()
    {
        var name = Unique("RESULT");
        await Client.CreateAsync("Categories", new { name });

        var page = await Client.QueryAsync("Categories", $"$filter=tolower(name) eq '{name.ToUpperInvariant()}'");

        Assert.AreEqual(Source.IgnoresCaseOfResults ? 1 : 0, page.Items.Count);
    }

    [TestMethod]
    public async Task AnEmojiHasALength()
    {
        var text = Unique("emoji");
        await Client.CreateAsync("Samples", new { name = "\U0001F6B2", text });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and length(name) eq {(Source.CountsEmojiAsTwo ? 2 : 1)}");

        Assert.AreEqual(1, page.Items.Count);
    }

    [TestMethod]
    public async Task TheZeroCharacterIsKeptOrRefused()
    {
        var response = await Client.PostAsync("Samples", new { name = "a\0b" });

        Assert.AreEqual(Source.KeepsTheZeroCharacter, response.Status == HttpStatusCode.OK, response.ToString());
    }

    [TestMethod]
    public async Task AQuoteIsAnOrdinaryCharacter()
    {
        var name = Unique("O'Brien");
        await Client.CreateAsync("Categories", new { name });

        var page = await Client.QueryAsync("Categories", $"$filter=name eq '{name.Replace("'", "''")}'");

        Assert.AreEqual(name, page.List("name"));
    }

    private async Task<Guid> SeedAsync()
    {
        var category = Guid.NewGuid();
        await App.SaveAsync(TestUser.Administrator, context =>
        {
            context.Add("Categories", new JObject { ["id"] = category, ["name"] = "Texts" });
            foreach (var name in Names)
                context.Add("Products", new JObject { ["name"] = name, ["code"] = Unique("t"), ["categoryid"] = category });
        });
        return category;
    }
}
