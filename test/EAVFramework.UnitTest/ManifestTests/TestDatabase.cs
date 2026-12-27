using EAVFramework.DataSources;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>
    /// An empty database for one test. SQLite uses a file; PostgreSQL uses the server in the environment variable
    /// <c>ConnectionStrings__PostgreSql</c>. Without it the test is skipped, or fails when PostgreSql is listed in
    /// <c>EAV_CONFORMANCE_REQUIRE</c>, as in the conformance tests.
    /// </summary>
    internal sealed class TestDatabase : IAsyncDisposable
    {
        private readonly Func<Task> _delete;

        private TestDatabase(IEAVDataSource source, DbConnection connection, Func<Task> delete)
        {
            Source = source;
            Connection = connection;
            _delete = delete;
        }

        public IEAVDataSource Source { get; }

        public DbConnection Connection { get; }

        public string ConnectionString { get; private init; }

        public static async Task<TestDatabase> CreateAsync(string source)
        {
            var database = source == "Sqlite" ? CreateSqlite() : await CreatePostgreSqlAsync();
            await database.Connection.OpenAsync();
            return database;
        }

        public DynamicContext CreateContext(params JToken[] manifests) =>
            ManifestContext.Create(Source, ConnectionString, manifests);

        public async Task ExecuteAsync(string sql)
        {
            await using var transaction = await Connection.BeginTransactionAsync();
            await using var command = Connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }

        /// <summary>The rows of a query, each with its values separated by a comma.</summary>
        public async Task<string[]> QueryAsync(string sql)
        {
            await using var command = Connection.CreateCommand();
            command.CommandText = sql;
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new List<string>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(string.Join(",", Array.ConvertAll(values, value => FormattableString.Invariant($"{value}"))));
            }

            return rows.ToArray();
        }

        public async ValueTask DisposeAsync()
        {
            await Connection.DisposeAsync();
            await _delete();
        }

        private static TestDatabase CreateSqlite()
        {
            var file = Path.Combine(Path.GetTempPath(), $"eav-{Guid.NewGuid():N}.db");
            var connectionString = $"Data Source={file};Pooling=False";

            return new TestDatabase(ManifestContext.Source("Sqlite"), new SqliteConnection(connectionString), () =>
            {
                File.Delete(file);
                File.Delete($"{file}-migration");
                return Task.CompletedTask;
            }) { ConnectionString = connectionString };
        }

        private static async Task<TestDatabase> CreatePostgreSqlAsync()
        {
            var server = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
            if (string.IsNullOrEmpty(server))
                ReportMissing("PostgreSql", "Set ConnectionStrings__PostgreSql to a server where databases can be created.");

            var name = $"eav_{Guid.NewGuid():N}";
            await ExecuteAsync(server, $"CREATE DATABASE {name}");
            var connectionString = new NpgsqlConnectionStringBuilder(server) { Database = name, Pooling = false }.ConnectionString;

            return new TestDatabase(ManifestContext.Source("PostgreSql"), new NpgsqlConnection(connectionString),
                () => ExecuteAsync(server, $"DROP DATABASE {name} WITH (FORCE)")) { ConnectionString = connectionString };
        }

        private static void ReportMissing(string source, string message)
        {
            var required = (Environment.GetEnvironmentVariable("EAV_CONFORMANCE_REQUIRE") ?? "")
                .Split(',', StringSplitOptions.TrimEntries);

            if (required.Contains(source, StringComparer.OrdinalIgnoreCase))
                Assert.Fail(message);
            Assert.Inconclusive(message);
        }

        private static async Task ExecuteAsync(string connectionString, string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
