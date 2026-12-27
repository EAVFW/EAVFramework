using EAVFramework.DataSources;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>Migrations on real databases, with rows in the tables.</summary>
    [TestClass]
    public class PortableMigrationTests
    {
        private const string PartyId = "1B714972-8D0A-4FEB-B166-08D93C6AE328";
        private const string UserId = "3B714972-8D0A-4FEB-B166-08D93C6AE328";
        private const string OrderId = "2B714972-8D0A-4FEB-B166-08D93C6AE328";

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task AnUpgradeInThreeVersionsKeepsTheRows(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddRowsAsync(database);

            await MigrateAsync(database, 2);
            await MigrateAsync(database, 3);

            // TPT to TPC: the values of the base table are in the table of the customer.
            await AssertRowsAsync(database, $"SELECT \"Name\", \"Phone\", \"Level\" FROM {Table(database, "Customers")}", "Ada,12345678,3");
            await AssertRowsAsync(database, $"SELECT \"Name\", \"Weight\" FROM {Table(database, "Orders")} WHERE \"CustomerId\" = '{PartyId}'", "First,1.5");
            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "Orders")} WHERE \"Quantity\" = {(source == "Sqlite" ? "'5.0'" : "5")}", "1");
            await AssertForeignKeysAsync(database);
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task ADatabaseIsMigratedOnlyOnce(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 3);
            await AddRowsAsync(database, "Customers");

            await MigrateAsync(database, 3);

            await AssertRowsAsync(database, $"SELECT \"MigrationId\" FROM {Table(database, "__MigrationsHistory")} ORDER BY 1",
                "tests_1_0_0", "tests_1_0_1", "tests_1_0_2");
            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "Orders")}", "1");
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task AnAttributeThatBecomesRequiredIsRequiredByTheDatabase(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddOrderAsync(database, "NULL", 1);
            await database.ExecuteAsync($"DELETE FROM {Table(database, "Orders")}");

            await MigrateAsync(database, 2);

            var error = await AssertThrowsAsync(() => AddOrderAsync(database, "NULL", 2));
            StringAssert.Contains(error.Message, "Due");
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task ACascadeAddedLaterDeletesTheRows(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddRowsAsync(database);
            await MigrateAsync(database, 2);

            await database.ExecuteAsync($"DELETE FROM {Table(database, "Customers")}");

            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "Orders")}", "0");
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task TextIgnoresUpperAndLowerCase(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddRowsAsync(database);
            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "Orders")} WHERE \"Name\" = 'FIRST'", "1");

            // Version 2 makes the name longer.
            await MigrateAsync(database, 2);
            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "Orders")} WHERE \"Name\" = 'FIRST'", "1");
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task ANewRowHasARowVersionOfEightBytes(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddRowsAsync(database);

            await AssertRowsAsync(database, $"SELECT length(\"RowVersion\") FROM {Table(database, "Orders")}", "8");
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task AnUpgradeWithAnIndexThatHasTheNameOfAnEarlierOneChangesNothing(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, 1);
            await AddRowsAsync(database);
            var manifests = ManifestContext.UpgradeManifests(2);
            manifests[0].SelectToken("entities.Order")["keys"] = JToken.Parse("{'IX_Name':['Weight'],'Name':['Quantity']}");

            await using var context = database.CreateContext(manifests);
            var error = await Assert.ThrowsExceptionAsync<NotSupportedException>(() => database.Source.Schema.MigrateAsync(context, NullLogger.Instance));

            StringAssert.Contains(error.Message, "The index 'Name' of 'Orders' becomes 'IX_Orders_Name', but an index of 'Orders' has that name");
            await AssertRowsAsync(database, $"SELECT \"MigrationId\" FROM {Table(database, "__MigrationsHistory")}", "tests_1_0_0");
            await AssertRowsAsync(database, $"SELECT \"Name\", \"Quantity\" FROM {Table(database, "Orders")}", "First,5");
        }

        [DataTestMethod]
        [DataRow("PostgreSql", "{'Name':['Name']}", "{'Name':{'columns':['Name'],'unique':false}}", true)]
        [DataRow("Sqlite", "{'Name':['Name']}", "{'Name':{'columns':['Name'],'unique':false}}", true)]
        [DataRow("PostgreSql", "{'Name':['Name']}", "{}", true)]
        [DataRow("Sqlite", "{'Name':['Name']}", "{}", true)]
        [DataRow("PostgreSql", "{'Name':['Name']}", "{'Name':['Name','Quantity']}", true)]
        [DataRow("Sqlite", "{'Name':['Name']}", "{'Name':['Name','Quantity']}", true)]
        [DataRow("PostgreSql", "{'Name':{'columns':['Name'],'unique':false}}", "{'Name':['Name']}", false)]
        [DataRow("Sqlite", "{'Name':{'columns':['Name'],'unique':false}}", "{'Name':['Name']}", false)]
        public async Task AKeyCanBeChangedAndRemoved(string source, string before, string after, bool allowsTheSameNameAfter)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await MigrateAsync(database, OrdersWithKeys("1.0.0", before));
            await AddOrderAsync(database, "NULL", 1);
            if (allowsTheSameNameAfter)
                await AssertThrowsAsync(() => AddOrderAsync(database, "NULL", 2, id: UserId));

            await MigrateAsync(database, OrdersWithKeys("1.0.1", after), OrdersWithKeys("1.0.0", before));

            if (allowsTheSameNameAfter)
            {
                await database.ExecuteAsync($"UPDATE {Table(database, "Orders")} SET \"Quantity\" = 6");
                await AddOrderAsync(database, "NULL", 2, id: UserId);
            }
            else
                await AssertThrowsAsync(() => AddOrderAsync(database, "NULL", 2, id: UserId));
        }

        private static JToken OrdersWithKeys(string version, string keys)
        {
            var manifest = ManifestContext.ReadManifest("upgrade-1.json");
            manifest["version"] = version;
            manifest.SelectToken("entities.Order")["keys"] = JToken.Parse(keys);
            return manifest;
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task ThePermissionScriptCanRunAgain(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            await using var context = database.CreateContext(ManifestContext.ReadManifest("manifest.oidc.json"));
            await database.Source.Schema.MigrateAsync(context, NullLogger.Instance);
            var script = await PermissionScriptAsync(database.Source);

            await database.ExecuteAsync(script);
            var first = await CountSecurityRowsAsync(database);
            await database.ExecuteAsync(script);

            CollectionAssert.AreEqual(new[] { "Identities 2", "SecurityGroups 1", "SystemUsers 1", "SecurityRoles 1", "SecurityRoleAssignments 1",
                "SecurityGroupMembers 1", "Permissions 204", "SecurityRolePermissions 102" }, first);
            CollectionAssert.AreEqual(first, await CountSecurityRowsAsync(database));
            await AssertForeignKeysAsync(database);

            // The app finds the administrator, though the ids in the script are in lower case.
            var user = context.Model.GetEntityTypes().Single(entity => entity.GetTableName() == "SystemUsers");
            Assert.IsNotNull(await context.FindAsync(user.ClrType, Guid.Parse(UserId)));
        }

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task AppsThatStartTogetherMigrateANewDatabaseOnce(string source)
        {
            await using var database = await TestDatabase.CreateAsync(source);
            var schema = database.Source.Schema;
            var apps = Enumerable.Range(0, 8).Select(_ => database.CreateContext(ManifestContext.UpgradeManifests(3))).ToArray();

            // The first script of an app takes most of the time, and would spread the starts.
            foreach (var app in apps)
                schema.GenerateScript(app, MigrationsSqlGenerationOptions.Default);

            await Task.WhenAll(apps.Select(app => Task.Run(() => schema.MigrateAsync(app, NullLogger.Instance))));
            foreach (var app in apps)
                await app.DisposeAsync();

            await AssertRowsAsync(database, $"SELECT count(*) FROM {Table(database, "__MigrationsHistory")}", "3");
        }

        private static Task MigrateAsync(TestDatabase database, int version) =>
            MigrateAsync(database, ManifestContext.UpgradeManifests(version));

        private static async Task MigrateAsync(TestDatabase database, params JToken[] manifests)
        {
            await using var context = database.CreateContext(manifests);
            await database.Source.Schema.MigrateAsync(context, NullLogger.Instance);
        }

        private static async Task AddRowsAsync(TestDatabase database, string customerTable = "Parties")
        {
            await database.ExecuteAsync($"INSERT INTO {Table(database, customerTable)} (\"Id\", \"Name\", \"Phone\") VALUES ('{PartyId}', 'Ada', '12345678')");
            if (customerTable == "Parties")
                await database.ExecuteAsync($"INSERT INTO {Table(database, "Customers")} (\"Id\", \"Level\") VALUES ('{PartyId}', 3)");
            await AddOrderAsync(database, "'2026-01-02 03:04:05Z'", 1.5, $"'{PartyId}'");
        }

        private static Task AddOrderAsync(TestDatabase database, string due, double weight, string customer = "NULL", string id = OrderId) => database.ExecuteAsync(
            $"INSERT INTO {Table(database, "Orders")} (\"Id\", \"Name\", \"Quantity\", \"Due\", \"Weight\", \"CustomerId\") " +
            FormattableString.Invariant($"VALUES ('{id}', 'First', 5, {due}, {weight}, {customer})"));

        private static async Task<string> PermissionScriptAsync(IEAVDataSource source)
        {
            var parameters = new SQLClientParameterGenerator();
            var model = JsonSerializer.Deserialize<ManifestDefinition>(ManifestContext.ReadSpec("manifest.oidc.json"));
            var script = await source.Schema.CreatePermissionGenerator(parameters).CreateInitializationScript(model, "SystemUsers");

            return parameters.DoReplacements(script, new Dictionary<string, string>
            {
                ["DBSchema"] = ManifestContext.Schema,
                ["SystemAdminSecurityGroupId"] = PartyId.ToLowerInvariant(),
                ["UserGuid"] = UserId.ToLowerInvariant(),
                ["UserName"] = "Ada",
                ["UserEmail"] = "ada@example.test"
            });
        }

        private static async Task<string[]> CountSecurityRowsAsync(TestDatabase database)
        {
            var counts = new List<string>();
            foreach (var table in new[] { "Identities", "SecurityGroups", "SystemUsers", "SecurityRoles", "SecurityRoleAssignments",
                "SecurityGroupMembers", "Permissions", "SecurityRolePermissions" })
                counts.Add($"{table} {(await database.QueryAsync($"SELECT count(*) FROM {Table(database, table)}")).Single()}");
            return counts.ToArray();
        }

        // PostgreSQL checks foreign keys all the time; SQLite does not while a table is created again.
        private static async Task AssertForeignKeysAsync(TestDatabase database)
        {
            if (database.Source.Name == "Sqlite")
                await AssertRowsAsync(database, "PRAGMA foreign_key_check");
        }

        private static async Task AssertRowsAsync(TestDatabase database, string sql, params string[] expected) =>
            CollectionAssert.AreEqual(expected, await database.QueryAsync(sql), sql);

        private static async Task<DbException> AssertThrowsAsync(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (DbException exception)
            {
                return exception;
            }

            throw new AssertFailedException("The database accepted the row.");
        }

        private static string Table(TestDatabase database, string name) =>
            database.Source.Name == "Sqlite" ? $"\"{name}\"" : $"{ManifestContext.Schema}.\"{name}\"";
    }
}
