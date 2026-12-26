#nullable enable

using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// The database a model is published to.
    /// </summary>
    internal abstract class ModelDatabase(TargetDatabaseResourceAnnotation target)
    {
        public abstract string Name { get; }

        /// <summary>Creates the database unless it exists.</summary>
        public abstract Task CreateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken);

        /// <summary>Creates the tables of the model, the permissions and the first administrator.</summary>
        public abstract Task MigrateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken);

        /// <summary>Points a context at the database.</summary>
        public abstract void Configure(DbContextOptionsBuilder options, string connectionString);

        /// <summary>Points a context at the database, for the manifest of the model.</summary>
        protected abstract void ConfigureForManifest(DbContextOptionsBuilder options, string connectionString);

        /// <summary>Adds the test users that are missing, and their roles. The tables must be there.</summary>
        public async Task AddTestUsersAsync(string modelPath, IReadOnlyList<TestUser> users, ILogger logger, CancellationToken cancellationToken)
        {
            await using var context = await OpenAsync(modelPath, cancellationToken);
            await new TestUserSeeder(context, target.SystemUsersTableName ?? "SystemUsers", Guid.Parse(target.InitialSystemSecurityGroupId), logger)
                .SeedAsync(users, cancellationToken);
        }

        /// <summary>Opens a context for the manifest of the model, with its earlier versions.</summary>
        protected async Task<DynamicContext> OpenAsync(string modelPath, CancellationToken cancellationToken)
        {
            var connectionString = await GetConnectionStringAsync(cancellationToken);
            return Manifests(modelPath).Create(options => ConfigureForManifest(options, connectionString), target.Schema);
        }

        protected async Task<string> GetConnectionStringAsync(CancellationToken cancellationToken) =>
            await target.Database.ConnectionStringExpression.GetValueAsync(cancellationToken)
                ?? throw new InvalidOperationException($"The database '{Name}' has no connection string yet.");

        protected static ManifestContextFactory Manifests(string modelPath) => new(Path.GetDirectoryName(modelPath)!);

        public static ModelDatabase For(TargetDatabaseResourceAnnotation target, CreateSigninTokenAnnotation? signin = null) =>
            target.TargetDatabaseResource is null
                ? new DataSourceModelDatabase(target)
                : new SqlServerModelDatabase(target, signin?.SqlExtender);
    }
}
