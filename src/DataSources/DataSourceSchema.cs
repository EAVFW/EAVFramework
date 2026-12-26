#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// How a data source creates and upgrades the tables of a manifest. What is not overridden is left to
    /// the migrations generator of the EF Core provider.
    /// </summary>
    public abstract class DataSourceSchema
    {
        /// <summary>
        /// Whether tables can be kept apart in database schemas, so that two schemas can have a table of the same name.
        /// </summary>
        public virtual bool SupportsSchemas => true;

        /// <summary>
        /// Changes the operations of one migration, written with SQL Server in mind, to what this source needs.
        /// </summary>
        /// <param name="operations">The operations of the migration, to be changed in place.</param>
        /// <param name="earlier">
        /// The adapted operations of all earlier migrations, oldest first. They are generated on first use
        /// and shared, so they must not be changed.
        /// </param>
        public virtual void AdaptOperations(List<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier)
        {
        }

        /// <summary>
        /// Describes the tables as they are after a migration, for providers that need it to alter a table.
        /// </summary>
        /// <param name="operations">The adapted operations up to and including the migration, oldest first.</param>
        public virtual void BuildTargetModel(ModelBuilder modelBuilder, IEnumerable<MigrationOperation> operations)
        {
        }

        /// <summary>Brings the database of the context up to the latest manifest.</summary>
        public virtual Task MigrateAsync(DbContext context, ILogger logger, CancellationToken cancellationToken = default)
        {
            var script = GenerateScript(context, MigrationsSqlGenerationOptions.Idempotent |
                MigrationsSqlGenerationOptions.Script | MigrationsSqlGenerationOptions.NoTransactions);
            logger.LogInformation("Migrating: {SQL}", script);

            return MigrationScriptRunner.RunAsync(context, SplitScript(script), logger, CommandTimeout(context), cancellationToken);
        }

        /// <summary>
        /// The seconds each command of <see cref="MigrateAsync"/> may take, 0 for no limit, or null for the default of the driver.
        /// </summary>
        protected virtual int? CommandTimeout(DbContext context) => null;

        /// <summary>Generates one script that brings a database from any earlier version to the latest.</summary>
        public virtual string GenerateScript(DbContext context, MigrationsSqlGenerationOptions options) =>
            context.GetService<IMigrator>().GenerateScript(options: options);

        /// <summary>Splits a script into the commands to send one at a time.</summary>
        public virtual IEnumerable<string> SplitScript(string script) => new[] { script };

        /// <summary>The generator of the script that adds permissions and the first administrator.</summary>
        public abstract IManifestPermissionGenerator CreatePermissionGenerator(IParameterGenerator parameters);
    }
}
