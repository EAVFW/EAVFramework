using EAVFramework.Extensions.Aspire.Hosting.Publishing;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    /// <summary>
    /// Publishes a model to a new database and adds test users, or a new version, to it. Each data source runs all tests.
    /// </summary>
    public abstract partial class TestUserDatabaseTests
    {
        private const string AdministratorEmail = "admin@example.test";
        private const string AdministratorRole = "System Administrator";

        private TestFolder _folder = null!;
        private ModelDatabase _database = null!;
        private string _modelPath = null!;
        private MessageLogger _logger = null!;

        protected string DatabaseName { get; } = $"testusers_{Guid.NewGuid():N}";

        private protected abstract TargetDatabaseResourceAnnotation CreateTarget(string folder);

        protected abstract DbConnection Connect();

        protected abstract Task DropAsync();

        protected virtual string Table(string name) => $"\"dbo\".\"{name}\"";

        [TestInitialize]
        public async Task PublishTheModel()
        {
            _folder = new TestFolder();
            _folder.Write("obj/manifest.g.json", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Manifests", "security.json")));
            _modelPath = Path.Combine(_folder.FullName, "Model.csproj");
            _logger = new MessageLogger();

            var target = CreateTarget(_folder.FullName);
            target.InitialEmail = AdministratorEmail;
            target.InitialIdentity = Guid.NewGuid();
            target.InitialUsername = "Admin Example";
            target.UserPrincipalName = "AdminExample";

            _database = ModelDatabase.For(target);
            await _database.CreateAsync(_modelPath, _logger, CancellationToken.None);
            await _database.MigrateAsync(_modelPath, _logger, CancellationToken.None);
        }

        [TestCleanup]
        public async Task RemoveTheDatabase()
        {
            if (_database is not null)
                await DropAsync();

            _folder?.Dispose();
        }

        [TestMethod]
        public async Task EachStartGivesTheSameUsersAndRoles()
        {
            TestUser[] users =
            [
                new("Dev Example", "dev@example.test", "Developer", [AdministratorRole]),
                new("Sam Example", "sam@example.test", "Seller", []),
            ];

            await AddAsync(users);
            var first = await ReadAsync();
            await AddAsync(users);

            CollectionAssert.AreEquivalent(new[]
            {
                $"{AdministratorEmail}: ", $"dev@example.test: {AdministratorRole}", "sam@example.test: ",
            }, first);
            CollectionAssert.AreEquivalent(first, await ReadAsync());
            Assert.AreEqual("Dev Example", await ScalarAsync(
                $"SELECT i.\"Name\" FROM {Table("Identities")} i JOIN {Table("SystemUsers")} u ON u.\"Id\" = i.\"Id\" WHERE u.\"Email\" = 'dev@example.test'"));
        }

        [TestMethod]
        public async Task AUserThatExistsIsKeptAndGetsTheMissingRole()
        {
            await AddAsync(new TestUser("Another Name", AdministratorEmail.ToUpperInvariant(), "Administrator", [AdministratorRole.ToLowerInvariant()]));

            CollectionAssert.AreEquivalent(new[] { $"{AdministratorEmail}: {AdministratorRole}" }, await ReadAsync());
        }

        [TestMethod]
        public async Task ARoleThatTheAppDoesNotHaveIsMadeWithoutPermissions()
        {
            TestUser[] users =
            [
                new("Dev Example", "dev@example.test", "Developer", ["Sales", AdministratorRole]),
                new("Sam Example", "sam@example.test", "Seller", ["sales"]),
            ];

            await AddAsync(users);
            await AddAsync(users);

            var lines = await ReadAsync();
            CollectionAssert.AreEquivalent(new[]
            {
                $"{AdministratorEmail}: ", $"dev@example.test: {AdministratorRole}", "dev@example.test: Sales", "sam@example.test: Sales",
            }, lines);
            Assert.AreEqual(1L, Convert.ToInt64(await ScalarAsync($"SELECT COUNT(*) FROM {Table("SecurityRoles")} WHERE \"Name\" = 'Sales'")));
            Assert.AreEqual(0L, Convert.ToInt64(await ScalarAsync($"""
                SELECT COUNT(*) FROM {Table("SecurityRolePermissions")} p JOIN {Table("SecurityRoles")} r ON r."Id" = p."SecurityRoleId" WHERE r."Name" = 'Sales'
                """)));

            var warning = _logger.Warnings.Single(message => message.Contains("role"));
            StringAssert.Contains(warning, "Made the role 'Sales' for the test user dev@example.test");
            StringAssert.Contains(warning, $"only these roles: '{AdministratorRole}'");
            StringAssert.Contains(warning, "no permissions");
        }

        private Task AddAsync(params TestUser[] users) => _database.AddTestUsersAsync(_modelPath, users, _logger, CancellationToken.None);

        /// <summary>One line for each user and each role of a user.</summary>
        private async Task<List<string>> ReadAsync()
        {
            var lines = new List<string>();
            await using var connection = Connect();
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT u."Email", r."Name" FROM {Table("SystemUsers")} u
                LEFT JOIN {Table("SecurityRoleAssignments")} a ON a."IdentityId" = u."Id"
                LEFT JOIN {Table("SecurityRoles")} r ON r."Id" = a."SecurityRoleId"
                """;
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                lines.Add($"{reader[0]}: {reader[1]}");

            return lines;
        }

        private async Task<object?> ScalarAsync(string sql)
        {
            await using var connection = Connect();
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            return await command.ExecuteScalarAsync();
        }

        private sealed class MessageLogger : ILogger
        {
            public List<string> Warnings { get; } = [];

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Warning)
                    Warnings.Add(formatter(state, exception));
            }
        }
    }
}
