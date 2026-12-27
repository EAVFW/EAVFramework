using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources.PostgreSql;
using EAVFramework.DataSources.Sqlite;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using System;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public class SqliteTestUserTests : TestUserDatabaseTests
    {
        private string _connectionString = null!;

        private protected override TargetDatabaseResourceAnnotation CreateTarget(string folder)
        {
            var database = new SqliteDatabaseResource("sqlite-db", Path.Combine(folder, "app.db"));
            _connectionString = $"Data Source={database.Path}";
            return new TargetDatabaseResourceAnnotation(database, new SqliteDataSource());
        }

        protected override DbConnection Connect() => new SqliteConnection(_connectionString);

        protected override string Table(string name) => $"\"{name}\"";

        protected override Task DropAsync()
        {
            SqliteConnection.ClearAllPools();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// The tests on a database server. Each test makes a database of its own there, and removes it. They are
    /// skipped until <c>EAV_CONFORMANCE_&lt;NAME&gt;</c> has the connection string of a server.
    /// </summary>
    public abstract class ServerTestUserTests(string source) : TestUserDatabaseTests
    {
        protected string Server
        {
            get
            {
                var variable = $"EAV_CONFORMANCE_{source}";
                var server = Environment.GetEnvironmentVariable(variable);
                if (string.IsNullOrEmpty(server))
                    Assert.Inconclusive($"Set {variable} to the connection string of a server to run this test.");

                return server!;
            }
        }

        protected static async Task DropAsync(DbConnection server, string sql)
        {
            await using (server)
            {
                await server.OpenAsync();
                await using var command = server.CreateCommand();
                command.CommandText = sql;
                command.CommandTimeout = 300;
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    [TestClass]
    public class PostgreSqlTestUserTests() : ServerTestUserTests("POSTGRESQL")
    {
        private string ConnectionString => new NpgsqlConnectionStringBuilder(Server) { Database = DatabaseName }.ConnectionString;

        // Upper and lower case are kept apart, which is the hardest case for finding a user by email.
        private protected override TargetDatabaseResourceAnnotation CreateTarget(string folder) =>
            new(new ConnectionStringDatabase(DatabaseName, ConnectionString), new PostgreSqlDataSource(CaseInsensitive: false));

        protected override DbConnection Connect() => new NpgsqlConnection(ConnectionString);

        protected override Task DropAsync() =>
            DropAsync(new NpgsqlConnection(Server), $"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)");

        private sealed class ConnectionStringDatabase(string name, string connectionString) : Resource("database"), IResourceWithConnectionString
        {
            public string DatabaseName { get; } = name;

            public ReferenceExpression ConnectionStringExpression => ReferenceExpression.Create($"{connectionString}");
        }
    }

    /// <summary>Goes through the resources of Aspire, as <c>WithSqlServerDB</c> does.</summary>
    [TestClass]
    public class SqlServerTestUserTests() : ServerTestUserTests("SQLSERVER")
    {
        private SqlServerDatabaseResource _database = null!;

        private protected override TargetDatabaseResourceAnnotation CreateTarget(string folder)
        {
            var server = new SqlConnectionStringBuilder(Server);
            var address = server.DataSource.Split(',');
            var builder = DistributedApplication.CreateBuilder();
            var sqlServer = builder.AddSqlServer("sqlserver", builder.AddParameter("password", server.Password, secret: true));
            var endpoint = sqlServer.Resource.Annotations.OfType<EndpointAnnotation>().Single(e => e.Protocol == ProtocolType.Tcp);
            endpoint.AllocatedEndpoint = new AllocatedEndpoint(endpoint, address[0], int.Parse(address[1]));

            _database = sqlServer.AddDatabase("sql-db", DatabaseName).Resource;
            _database.Annotations.Add(new UpgradeOnStartAnnotation());
            return new TargetDatabaseResourceAnnotation(_database.Name, _database);
        }

        [TestMethod]
        public async Task ANewVersionIsSkippedUntilTheAppHostAsksForIt()
        {
            var applied = ReadApplied();
            _database.Annotations.Clear();
            BeginVersion("1.0.1", AddNickname);

            await MigrateAsync();

            Assert.IsFalse(await HasNicknameAsync());
            Assert.AreEqual(applied, ReadApplied());
        }

        protected override DbConnection Connect() =>
            new SqlConnection(new SqlConnectionStringBuilder(Server) { InitialCatalog = DatabaseName }.ConnectionString);

        protected override Task DropAsync() => DropAsync(new SqlConnection(Server), $"""
            IF DB_ID('{DatabaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{DatabaseName}];
            END
            """);
    }
}
