using System.Net;
using EAVFramework.Conformance.Sources;
using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>An app on PostgreSQL can keep upper and lower case apart. It works without a collation of its own.</summary>
[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlCaseSensitiveTests() : ConformanceSuite(TestedSources.PostgreSql)
{
    protected override void Configure(DbContextOptionsBuilder options) =>
        options.UseEAVDataSource(new DataSources.PostgreSql.PostgreSqlDataSource(CaseInsensitive: false));

    [TestMethod]
    public async Task TextIsFoundInTheCaseItWasWritten()
    {
        var name = Unique("Case");
        await Client.CreateAsync("Categories", new { name });

        foreach (var filter in new[] { "name eq '{0}'", "contains(name,'{0}')", "startswith(name,'{0}')" })
        {
            Assert.AreEqual(1, (await Client.QueryAsync("Categories", "$filter=" + string.Format(filter, name))).Items.Count, filter);
            Assert.AreEqual(0, (await Client.QueryAsync("Categories", "$filter=" + string.Format(filter, name.ToLowerInvariant()))).Items.Count, filter);
        }
    }

    [TestMethod]
    public async Task AKeyMayDifferInCaseOnly()
    {
        var code = Unique("Key");

        await Client.CreateAsync("Products", new { name = "First", code });
        await Client.CreateAsync("Products", new { name = "Second", code = code.ToUpperInvariant() });

        Assert.AreEqual(HttpStatusCode.InternalServerError, (await Client.PostAsync("Products", new { name = "Third", code })).Status);
    }

    [TestMethod]
    public async Task NoColumnHasTheCollationOfTheFramework() => await App.WithContextAsync(async context =>
        Assert.AreEqual(0, await context.Context.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_attribute a JOIN pg_collation c ON c.oid = a.attcollation JOIN pg_class t ON t.oid = a.attrelid JOIN pg_namespace n ON n.oid = t.relnamespace WHERE c.collname = 'eav_ci' AND n.nspname = {context.Context.Model.GetEntityTypes().First().GetSchema()}")
            .SingleAsync()));
}
