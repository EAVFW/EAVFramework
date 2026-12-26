#nullable enable

using EAVFramework.DataSources;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// Publishes a model through its <see cref="IEAVDataSource"/>. Runs on every start: an unchanged
    /// model changes nothing, a new version of it upgrades the database.
    /// </summary>
    internal sealed class DataSourceModelDatabase(TargetDatabaseResourceAnnotation target) : ModelDatabase
    {
        private readonly IEAVDataSource _dataSource = target.DataSource;

        public override string Name => target.TargetDatabaseResourceName;

        public override void Configure(DbContextOptionsBuilder options, string connectionString) =>
            _dataSource.Configure(options, connectionString, target.Schema);

        public override async Task CreateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken)
        {
            var options = new DbContextOptionsBuilder<DbContext>();
            Configure(options, await GetConnectionStringAsync(cancellationToken));

            // The database is created without a manifest, so the model is kept the way EF Core does it itself.
            options.ReplaceService<IModelCacheKeyFactory, ModelCacheKeyFactory>();

            await using var context = new DbContext(options.Options);
            var creator = context.GetService<IRelationalDatabaseCreator>();

            if (await creator.ExistsAsync(cancellationToken))
                return;

            logger.LogInformation("Creating the {DataSource} database {DatabaseName}", _dataSource.Name, Name);
            await creator.CreateAsync(cancellationToken);
        }

        public override async Task MigrateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken)
        {
            await using var context = await OpenAsync(modelPath, cancellationToken);
            await _dataSource.Schema.MigrateAsync(context, logger, cancellationToken);

            var script = await CreateAdministratorScriptAsync(modelPath);
            await MigrationScriptRunner.RunAsync(context, _dataSource.Schema.SplitScript(script), logger, cancellationToken);
        }

        private async Task<string> CreateAdministratorScriptAsync(string modelPath)
        {
            var parameters = new SQLClientParameterGenerator();
            var script = await _dataSource.Schema.CreatePermissionGenerator(parameters)
                .CreateInitializationScript(Manifests(modelPath).ReadDefinition(), target.SystemUsersTableName);

            return parameters.DoReplacements(script, new Dictionary<string, string>
            {
                ["DBSchema"] = target.Schema,
                ["SystemAdminSecurityGroupId"] = Guid.Parse(target.InitialSystemSecurityGroupId).ToString().ToUpperInvariant(),
                ["UserGuid"] = target.InitialIdentity.ToString().ToUpperInvariant(),
                ["UserName"] = Escape(target.InitialUsername),
                ["UserEmail"] = Escape(target.InitialEmail),
                ["UserPrincipalName"] = Escape(target.UserPrincipalName),
            });
        }

        private async Task<DynamicContext> OpenAsync(string modelPath, CancellationToken cancellationToken) =>
            Manifests(modelPath).Create(_dataSource, await GetConnectionStringAsync(cancellationToken), target.Schema);

        private async Task<string> GetConnectionStringAsync(CancellationToken cancellationToken) =>
            await target.Database.ConnectionStringExpression.GetValueAsync(cancellationToken)
                ?? throw new InvalidOperationException($"The database '{Name}' has no connection string yet.");

        private static ManifestContextFactory Manifests(string modelPath) => new(Path.GetDirectoryName(modelPath)!);

        private static string Escape(string? text) => (text ?? "").Replace("'", "''");
    }
}
