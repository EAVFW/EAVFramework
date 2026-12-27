using EAVFramework.DataSources.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Npgsql;
using System;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>What an app needs to migrate a PostgreSQL database: time, and few rights.</summary>
    [TestClass]
    public class PostgreSqlMigrationTests
    {
        private const string TakeLock = "SELECT pg_advisory_xact_lock(297448916567)";
        private const string CreateCollation =
            "CREATE COLLATION public.eav_ci (provider = icu, locale = 'und-u-ks-level2', deterministic = false)";

        private static readonly TimeSpan LongerThanTheDriverWaits = TimeSpan.FromSeconds(33);
        private static readonly TimeSpan LongerThanTheAppWaits = TimeSpan.FromSeconds(20);

        [DataTestMethod]
        [DataRow(null, null, true, DisplayName = "No time limit of its own")]
        [DataRow(2, null, false, DisplayName = "The limit of the context")]
        [DataRow(null, 2, false, DisplayName = "The limit in the connection string")]
        public async Task AMigrationHasTheTimeLimitOfTheApp(int? contextLimit, int? connectionLimit, bool succeeds)
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            await MigrateAsync(database, database.ConnectionString, 1);
            var connectionString = new NpgsqlConnectionStringBuilder(database.ConnectionString);
            if (connectionLimit is int seconds)
                connectionString.CommandTimeout = seconds;

            // Somebody reads the table, so the upgrade cannot change it.
            await using var reading = await database.Connection.BeginTransactionAsync();
            await database.QueryAsync($"SELECT count(*) FROM {ManifestContext.Schema}.\"Orders\"");
            var migration = MigrateAsync(database, connectionString.ConnectionString, 2, configure: context => context.Database.SetCommandTimeout(contextLimit));
            await Task.WhenAny(migration, Task.Delay(succeeds ? LongerThanTheDriverWaits : LongerThanTheAppWaits));
            Assert.AreEqual(succeeds, !migration.IsCompleted);
            await reading.RollbackAsync();

            if (succeeds)
                await migration;
            else
                Assert.IsInstanceOfType(await AssertFailsAsync(migration), typeof(TimeoutException));
        }

        [TestMethod]
        public async Task AnAppThatWaitsForAnotherOneSaysSo()
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            var other = new NpgsqlConnectionStringBuilder(database.ConnectionString) { ApplicationName = "The other app" };
            await using var connection = new NpgsqlConnection(other.ConnectionString);
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using (var command = new NpgsqlCommand(TakeLock, connection, transaction))
                await command.ExecuteNonQueryAsync();
            var log = new WaitingLog();

            var migration = MigrateAsync(database, database.ConnectionString, 1, log);
            var message = await log.Message.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.IsFalse(migration.IsCompleted);
            await transaction.RollbackAsync();
            await migration;

            StringAssert.Contains(message, "The other app");
        }

        [TestMethod]
        public async Task ARoleMayNeedNoRightsInPublicWhenTheCollationIsThere()
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            await database.ExecuteAsync(CreateCollation);

            await WithRoleAsync(database, $"CREATE, CONNECT ON DATABASE {database.Connection.Database}", async connectionString =>
            {
                await MigrateAsync(database, connectionString, 1);
                await MigrateAsync(database, connectionString, 3);
            });
        }

        [TestMethod]
        public async Task ARoleThatReadsAndWritesRowsStartsAnAppWithNothingToMigrate()
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            await MigrateAsync(database, database.ConnectionString, 2);

            await WithRoleAsync(database, $"USAGE ON SCHEMA {ManifestContext.Schema}", async connectionString =>
            {
                await database.ExecuteAsync("GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES " +
                    $"IN SCHEMA {ManifestContext.Schema} TO {new NpgsqlConnectionStringBuilder(connectionString).Username}");

                await MigrateAsync(database, connectionString, 2);
                Assert.AreEqual(PostgresErrorCodes.InsufficientPrivilege,
                    (await AssertFailsAsync(MigrateAsync(database, connectionString, 3)) as PostgresException)?.SqlState);
            });
        }

        [TestMethod]
        public async Task TheHistoryIsCreatedOnceInASchemaWithAnyName()
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            var options = new DbContextOptionsBuilder().UseEAVPostgreSql(database.ConnectionString, "It's \"my\" schema").Options;
            await using var context = new DbContext(options);
            var script = context.GetService<IHistoryRepository>().GetCreateIfNotExistsScript();

            await database.ExecuteAsync(script);
            await database.ExecuteAsync(script);

            CollectionAssert.AreEqual(new[] { "It's \"my\" schema" },
                await database.QueryAsync("SELECT schemaname FROM pg_tables WHERE tablename = '__MigrationsHistory'"));
        }

        [TestMethod]
        public async Task AServerThatIsTooOldIsRefusedByItsVersion()
        {
            await using var server = new PostgreSqlServerStub("17.6");
            await using var context = ManifestContext.Create(ManifestContext.Source("PostgreSql"), server.ConnectionString, ManifestContext.UpgradeManifests(1));

            var error = await AssertFailsAsync(ManifestContext.Source("PostgreSql").Schema.MigrateAsync(context, NullLogger.Instance));

            Assert.IsInstanceOfType(error, typeof(NotSupportedException));
            StringAssert.Contains(error.Message, "17.6");
            StringAssert.Contains(error.Message, "PostgreSQL 18 or later");
        }

        [DataTestMethod]
        [DataRow("NaN", PostgresErrorCodes.FeatureNotSupported)]
        [DataRow("Infinity", PostgresErrorCodes.NumericValueOutOfRange)]
        [DataRow("1e+300", PostgresErrorCodes.NumericValueOutOfRange)]
        public async Task ANumberThatIsNoDecimalStopsTheUpgrade(string number, string code)
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            await MigrateAsync(database, database.ConnectionString, 1);
            await database.ExecuteAsync(
                $"INSERT INTO tests.\"Orders\" (\"Id\", \"Due\", \"Weight\") VALUES (gen_random_uuid(), now(), '{number}')");
            var manifests = ManifestContext.UpgradeManifests(2);
            manifests[0].SelectToken("entities.Order.attributes.Weight")["type"] =
                new JObject { ["type"] = "decimal", ["sql"] = new JObject { ["precision"] = 18, ["scale"] = 4 } };

            await using var context = database.CreateContext(manifests);
            var error = await AssertFailsAsync(database.Source.Schema.MigrateAsync(context, NullLogger.Instance));

            Assert.AreEqual(code, (error as PostgresException)?.SqlState, error.Message);
            CollectionAssert.AreEqual(new[] { number }, await database.QueryAsync("SELECT \"Weight\"::text FROM tests.\"Orders\""));
        }

        [TestMethod]
        public async Task ATableWithAnAttributeThatIsTooLongIsNotCreated()
        {
            await using var database = await TestDatabase.CreateAsync("PostgreSql");
            var name = new string('a', 64);
            var manifest = ManifestContext.UpgradeManifests(1)[0];
            var attributes = (JObject)manifest.SelectToken("entities.Order.attributes");
            attributes["Long"] = new JObject { ["schemaName"] = name, ["logicalName"] = name, ["type"] = new JObject { ["type"] = "integer" } };

            await using var context = database.CreateContext(manifest);
            var error = await AssertFailsAsync(database.Source.Schema.MigrateAsync(context, NullLogger.Instance));

            StringAssert.Contains(error.Message, $"'{name}'");
            CollectionAssert.AreEqual(new[] { "0" },
                await database.QueryAsync($"SELECT count(*) FROM pg_namespace WHERE nspname = '{ManifestContext.Schema}'"));
        }

        /// <summary>Gives the test a role with one kind of rights, and none in the schema public.</summary>
        private static async Task WithRoleAsync(TestDatabase database, string rights, Func<string, Task> test)
        {
            var role = $"eav_{Guid.NewGuid():N}";
            await database.ExecuteAsync($"CREATE ROLE {role} LOGIN PASSWORD '{role}'; GRANT {rights} TO {role}");
            try
            {
                await test(new NpgsqlConnectionStringBuilder(database.ConnectionString) { Username = role, Password = role }.ConnectionString);
            }
            finally
            {
                await database.ExecuteAsync($"DROP OWNED BY {role} CASCADE; DROP ROLE {role}");
            }
        }

        private static async Task MigrateAsync(TestDatabase database, string connectionString, int version,
            ILogger logger = null, Action<DbContext> configure = null)
        {
            await using var context = ManifestContext.Create(database.Source, connectionString, ManifestContext.UpgradeManifests(version));
            configure?.Invoke(context);
            await database.Source.Schema.MigrateAsync(context, logger ?? NullLogger.Instance);
        }

        /// <summary>The innermost exception.</summary>
        private static async Task<Exception> AssertFailsAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                return exception.GetBaseException();
            }

            throw new AssertFailedException("The migration succeeded.");
        }
    }
}
