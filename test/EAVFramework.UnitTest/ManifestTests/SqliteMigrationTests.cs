using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>Apps that stop while they migrate a SQLite database, and apps that come after them.</summary>
    [TestClass]
    public class SqliteMigrationTests
    {
        private const string LockTable = "CREATE TABLE IF NOT EXISTS \"__EFMigrationsLock\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Timestamp\" TEXT NOT NULL)";

        [TestMethod]
        public async Task AnAppStartsAfterOneThatWasKilledWhileItMigrated()
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            await MigrateAsync(database, 1);
            await database.ExecuteAsync(LockTable);
            await database.ExecuteAsync("INSERT INTO \"__EFMigrationsLock\" VALUES (1, '2026-01-01 00:00:00')");

            await MigrateAsync(database, 2).WaitAsync(TimeSpan.FromSeconds(30));

            await AssertMigrationsAsync(database, 2);
        }

        [TestMethod]
        public async Task AnAppWaitsAsLongAsAnotherOneMigrates()
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            var working = new PausingInterceptor();
            var waiting = new CountingInterceptor();

            var first = MigrateAsync(database, 2, working);
            await working.Paused;
            var second = Task.Run(() => MigrateAsync(database, 2, waiting));
            await Task.Delay(TimeSpan.FromSeconds(3));

            Assert.IsFalse(second.IsCompleted);
            Assert.AreEqual(0, waiting.Tables, "The second app creates tables while the first one migrates.");

            working.Continue();
            await Task.WhenAll(first, second);
            Assert.AreEqual(0, waiting.Tables);
            await AssertMigrationsAsync(database, 2);
        }

        [TestMethod]
        public async Task AnAppThatWaitsForAnotherOneSaysSo()
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            await MigrateAsync(database, 1);
            var commands = new CountingInterceptor();
            var log = new WaitingLog();

            // Another app has the lock, and does nothing with the database that would make this one wait.
            Task migration;
            await using (new FileStream(LockFile(database), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                migration = Task.Run(() => MigrateAsync(database, 2, log, commands));
                await Task.WhenAny(log.Message, migration, Task.Delay(TimeSpan.FromSeconds(30)));

                Assert.IsTrue(log.Message.IsCompleted, "The app does not say that it waits.");
                StringAssert.Contains(await log.Message, database.Connection.DataSource);
                await Task.Delay(TimeSpan.FromSeconds(1));
                Assert.IsFalse(migration.IsCompleted);
                Assert.AreEqual(0, commands.Commands, "The app changes the database while another one has the lock.");
                await AssertMigrationsAsync(database, 1);
            }

            await migration;
            await AssertMigrationsAsync(database, 2);
        }

        [TestMethod]
        public async Task AnAppThatMayNotWriteTheLockSaysWhichFileItIs()
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            await MigrateAsync(database, 1);
            File.SetAttributes(LockFile(database), FileAttributes.ReadOnly);

            var error = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => MigrateAsync(database, 2));

            File.SetAttributes(LockFile(database), FileAttributes.Normal);
            StringAssert.Contains(error.Message, $"'{LockFile(database)}'");
            StringAssert.Contains(error.Message, "write");
            await AssertMigrationsAsync(database, 1);
        }

        [TestMethod]
        public async Task AConnectionChecksForeignKeysAfterAnUpgradeThatStops()
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            await MigrateAsync(database, 1);

            await using var context = CreateContext(database, 3, new FailingInterceptor("ef_temp_"));
            await context.Database.OpenConnectionAsync();
            await Assert.ThrowsExceptionAsync<StoppedException>(() => database.Source.Schema.MigrateAsync(context, NullLogger.Instance));

            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA foreign_keys";
            Assert.AreEqual(1L, await command.ExecuteScalarAsync());
        }

        [TestMethod]
        public async Task AnUpgradeThatStopsAtAnyCommandIsFinishedByTheNextStart()
        {
            var expected = await UpgradeAsync(failAt: int.MaxValue, stops: false);

            for (var command = 1; ; command++)
            {
                var actual = await UpgradeAsync(command, stops: true);
                if (actual == null)
                {
                    Assert.IsTrue(command > 10, "The upgrade has hardly any commands.");
                    return;
                }

                CollectionAssert.AreEqual(expected, actual, $"The upgrade stopped at command {command}.");
            }
        }

        /// <summary>
        /// Upgrades a database with rows in it, and starts again when that fails. Returns the tables and rows, or null
        /// when the upgrade should stop but has fewer commands than that.
        /// </summary>
        private static async Task<string[]> UpgradeAsync(int failAt, bool stops)
        {
            await using var database = await TestDatabase.CreateAsync("Sqlite");
            await MigrateAsync(database, 1);
            await database.ExecuteAsync("INSERT INTO \"Parties\" (\"Id\", \"Name\", \"Phone\") VALUES ('A', 'Ada', '1')");
            await database.ExecuteAsync("INSERT INTO \"Customers\" (\"Id\", \"Level\") VALUES ('A', 3)");
            await database.ExecuteAsync("INSERT INTO \"Orders\" (\"Id\", \"Name\", \"Quantity\", \"Due\", \"CustomerId\") VALUES ('B', 'First', 5, '2026-01-02 03:04:05', 'A')");

            try
            {
                await MigrateAsync(database, 3, new FailingInterceptor(failAt));
                if (stops)
                    return null;
            }
            catch (StoppedException)
            {
                await MigrateAsync(database, 3);
            }

            return (await database.QueryAsync("SELECT \"name\", \"sql\" FROM \"sqlite_master\" WHERE \"name\" NOT LIKE '%Lock%' ORDER BY 1"))
                .Concat(await database.QueryAsync("SELECT \"Name\", \"Phone\", \"Level\" FROM \"Customers\""))
                .Concat(await database.QueryAsync("SELECT \"Name\", \"Quantity\", \"Due\", \"CustomerId\" FROM \"Orders\""))
                .Concat(await database.QueryAsync("SELECT \"MigrationId\" FROM \"__MigrationsHistory\" ORDER BY 1"))
                .ToArray();
        }

        private static Task MigrateAsync(TestDatabase database, int version, params IInterceptor[] interceptors) =>
            MigrateAsync(database, version, NullLogger.Instance, interceptors);

        private static async Task MigrateAsync(TestDatabase database, int version, ILogger logger, params IInterceptor[] interceptors)
        {
            await using var context = CreateContext(database, version, interceptors);
            await database.Source.Schema.MigrateAsync(context, logger);
        }

        private static string LockFile(TestDatabase database) => $"{database.Connection.DataSource}-migration";

        private static DynamicContext CreateContext(TestDatabase database, int version, params IInterceptor[] interceptors) =>
            ManifestContext.Create(database.Source, database.ConnectionString,
                options => options.AddInterceptors(interceptors), ManifestContext.UpgradeManifests(version));

        private static async Task AssertMigrationsAsync(TestDatabase database, int count) => CollectionAssert.AreEqual(
            new[] { $"{count}" }, await database.QueryAsync("SELECT count(*) FROM \"__MigrationsHistory\""));

        private sealed class StoppedException : Exception
        {
        }

        private abstract class MigrationInterceptor : DbCommandInterceptor
        {
            public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
                InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                await BeforeAsync(command.CommandText);
                return result;
            }

            protected abstract Task BeforeAsync(string sql);
        }

        /// <summary>Stops before a command, the first being 1, or before the first one with a text in it.</summary>
        private sealed class FailingInterceptor : MigrationInterceptor
        {
            private readonly Func<string, int, bool> _fails;
            private int _commands;

            public FailingInterceptor(int failAt) => _fails = (_, command) => command == failAt;

            public FailingInterceptor(string text) => _fails = (sql, _) => sql.Contains(text);

            protected override Task BeforeAsync(string sql) =>
                _fails(sql, ++_commands) ? throw new StoppedException() : Task.CompletedTask;
        }

        /// <summary>Stops before the first table of the manifest until the test lets it go on.</summary>
        private sealed class PausingInterceptor : MigrationInterceptor
        {
            private readonly TaskCompletionSource _paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource _continue = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Paused => _paused.Task;

            public void Continue() => _continue.SetResult();

            protected override Task BeforeAsync(string sql)
            {
                if (!sql.Contains("\"Parties\"") || !_paused.TrySetResult())
                    return Task.CompletedTask;
                return _continue.Task;
            }
        }

        /// <summary>Counts the commands of an app, and the tables of the manifest that it creates.</summary>
        private sealed class CountingInterceptor : MigrationInterceptor
        {
            public int Commands { get; private set; }

            public int Tables { get; private set; }

            protected override Task BeforeAsync(string sql)
            {
                Commands++;
                if (sql.Contains("CREATE TABLE \"Parties\""))
                    Tables++;
                return Task.CompletedTask;
            }
        }
    }
}
