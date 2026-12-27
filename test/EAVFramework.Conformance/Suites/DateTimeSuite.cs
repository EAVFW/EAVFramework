using System.Globalization;
using System.Net;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>A moment is stored and answered in UTC, whatever offset it was given in.</summary>
public abstract class DateTimeSuite(DataSource source) : ConformanceSuite(source)
{
    [DataTestMethod]
    [DataRow("2024-06-15T12:30:45Z", "2024-06-15T12:30:45Z")]
    [DataRow("2024-06-15T12:30:45+02:00", "2024-06-15T10:30:45Z")]
    [DataRow("2024-01-01T00:30:00+01:00", "2023-12-31T23:30:00Z")]
    [DataRow("1900-01-01T00:00:00Z", "1900-01-01T00:00:00Z")]
    [DataRow("9999-12-31T23:59:59Z", "9999-12-31T23:59:59Z")]
    public async Task AMomentIsAnsweredInUtc(string written, string expected)
    {
        var id = await Client.CreateAsync("Samples", new { name = "Moment", moment = written });

        Assert.AreEqual(expected, (await Client.ReadAsync("Samples", id)).Value<string>("moment"));
    }

    [TestMethod]
    public async Task AMomentKeepsItsFractionOfASecond()
    {
        var written = DateTimeOffset.Parse("2024-06-15T12:30:45.1234567Z", CultureInfo.InvariantCulture);
        var id = await Client.CreateAsync("Samples", new { name = "Moment", moment = written });

        var answer = DateTimeOffset.Parse((await Client.ReadAsync("Samples", id)).Value<string>("moment")!, CultureInfo.InvariantCulture);

        Assert.IsTrue((answer - written).Duration() < Source.SmallestTimeStep, $"{written:O} came back as {answer:O}.");
    }

    [TestMethod]
    public async Task TheFirstAndTheLastMomentAreOrdinaryMoments()
    {
        var text = Unique("extremes");
        await Client.CreateAsync("Samples", new { name = "first", text, moment = "0001-01-01T00:00:00Z" });
        await Client.CreateAsync("Samples", new { name = "last", text, moment = "9999-12-31T23:59:59.9999999Z" });

        Assert.AreEqual("first", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and year(moment) eq 1 and day(moment) eq 1")).List("name"));
        Assert.AreEqual("last", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and moment gt 9999-01-01T00:00:00Z")).List("name"));
        Assert.AreEqual("first", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and moment eq 0001-01-01T00:00:00Z")).List("name"));
        Assert.AreEqual("last", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and moment eq 9999-12-31T23:59:59.9999999Z")).List("name"));
        Assert.AreEqual("0001-01-01T00:00:00Z", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}'&$orderby=moment&$top=1")).Items[0].Value<string>("moment"));
    }

    /// <summary>Entity Framework writes a value into the SQL itself when a query has it as a constant.</summary>
    [TestMethod]
    public Task TheFirstAndTheLastMomentAreOrdinaryMomentsInSqlToo() => App.WithContextAsync(context =>
    {
        var moment = context.Context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(DateTime))!;

        StringAssert.Contains(moment.GenerateSqlLiteral(DateTime.MinValue), "0001-01-01");
        StringAssert.Contains(moment.GenerateSqlLiteral(DateTime.MaxValue), "9999-12-31");
        return Task.CompletedTask;
    });

    [TestMethod]
    public async Task APatchedMomentIsAnsweredInUtc()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Moment", moment = "2024-06-15T12:00:00Z" });

        await Client.UpdateAsync("Samples", id, new { moment = "2024-07-01T09:00:00+02:00" });

        Assert.AreEqual("2024-07-01T07:00:00Z", (await Client.ReadAsync("Samples", id)).Value<string>("moment"));
    }

    [TestMethod]
    public async Task ADateIsAnsweredAsMidnight()
    {
        var id = await Client.CreateAsync("Samples", new { name = "Day", day = "2024-02-29" });

        Assert.AreEqual("2024-02-29T00:00:00Z", (await Client.ReadAsync("Samples", id)).Value<string>("day"));
    }

    [DataTestMethod]
    [DataRow("moment eq 2024-03-10T12:00:00Z", "noon")]
    [DataRow("moment eq 2024-03-10T13:00:00%2B01:00", "noon")]
    [DataRow("moment lt 2024-03-10T12:00:00Z", "morning")]
    [DataRow("moment ge 2024-03-10T12:00:00Z", "evening,noon")]
    [DataRow("year(moment) eq 2024 and month(moment) eq 3 and day(moment) eq 10", "evening,morning,noon")]
    [DataRow("hour(moment) eq 12", "noon")]
    [DataRow("time(moment) eq 12:00:00", "noon")]
    [DataRow("time(moment) gt 06:00:00", "evening,noon")]
    [DataRow("date(moment) eq 2024-03-10 and fractionalseconds(moment) eq 0.5", "evening")]
    public async Task RecordsAreFoundByMoment(string filter, string expected)
    {
        var text = Unique("day");
        await Client.CreateAsync("Samples", new { name = "morning", text, moment = "2024-03-10T06:00:00Z" });
        await Client.CreateAsync("Samples", new { name = "noon", text, moment = "2024-03-10T12:00:00Z" });
        await Client.CreateAsync("Samples", new { name = "evening", text, moment = "2024-03-10T18:00:00.5Z" });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and {filter}&$orderby=name");

        Assert.AreEqual(expected, page.List("name"));
    }

    /// <summary>What counts is how often the clock passes a whole second, not how much time goes by.</summary>
    [DataTestMethod]
    [DataRow("datediffsecond(moment,2024-03-10T12:00:01.1Z)", "eq 1")]
    [DataRow("datediffsecond(moment,2024-03-10T12:00:00.999Z)", "eq 0")]
    [DataRow("datediffsecond(moment,2024-03-10T11:59:59Z)", "eq -1")]
    [DataRow("datediffsecond(moment,2024-03-11T13:00:00%2B01:00)", "eq 86400")]
    [DataRow("datediffsecond(2024-03-10,moment)", "eq 43200")]
    [DataRow("datediffsecond(day,moment)", "eq 43200")]
    [DataRow("datediffsecond(moment,moment)", "eq 0")]
    [DataRow("datediffsecond(moment,now())", "gt 0")]
    [DataRow("datediffsecond(now(),moment)", "lt 0")]
    [DataRow("datediffsecond(now(),cast(moment,Edm.DateTimeOffset))", "lt cast(300,Edm.Decimal)")]
    [DataRow("datediffsecond(cast(moment,Edm.DateTimeOffset),2024-03-10T12:00:01.1Z)", "eq 1")]
    public async Task TheSecondsBetweenTwoMomentsAreCounted(string seconds, string expected)
    {
        var text = Unique("seconds");
        await Client.CreateAsync("Samples", new { name = "Moment", text, moment = "2024-03-10T12:00:00.9Z", day = "2024-03-10" });
        await Client.CreateAsync("Samples", new { name = "Without a moment", text });

        var page = await Client.QueryAsync("Samples", $"$filter=text eq '{text}' and cast({seconds},Edm.Decimal) {expected}");

        Assert.AreEqual("Moment", page.List("name"));
    }

    [TestMethod]
    public async Task SecondsAreComparedWithANumberWithoutACastUnlessTheSourceNeedsOne()
    {
        var response = await Client.GetAsync("Samples?$filter=datediffsecond(moment,now()) gt 300");

        Assert.AreEqual(Source.NeedsACastToCompareSeconds ? HttpStatusCode.InternalServerError : HttpStatusCode.OK, response.Status, response.Body);
    }

    [TestMethod]
    public async Task ManyYearsAreManySeconds()
    {
        var text = Unique("years");
        await Client.CreateAsync("Samples", new { name = "Moment", text, moment = "1900-01-01T00:00:00Z" });

        var response = await Client.GetAsync($"Samples?$filter=text eq '{text}' and cast(datediffsecond(moment,2000-01-01T00:00:00Z),Edm.Decimal) eq 3155673600");

        if (Source.CountsSecondsIn32Bits)
            Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status);
        else
            Assert.AreEqual("Moment", response.Require(HttpStatusCode.OK)["items"]!.Single().Value<string>("name"));
    }

    [TestMethod]
    public async Task MomentsAreSortedByTime()
    {
        var text = Unique("sort");
        await Client.CreateAsync("Samples", new { name = "second", text, moment = "2024-03-10T10:00:00Z" });
        await Client.CreateAsync("Samples", new { name = "first", text, moment = "2024-03-10T10:30:00+01:00" });

        Assert.AreEqual("first,second", (await Client.QueryAsync("Samples", $"$filter=text eq '{text}'&$orderby=moment")).List("name"));
    }
}
