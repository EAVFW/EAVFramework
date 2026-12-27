using EAVFramework.DataSources.Portable;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// SQLite has no schemas and can change little of a table, so EF Core creates it again from the target model.
    /// </summary>
    internal sealed class SqliteSchema() : PortableSchema("NOCASE")
    {
        private const string ScriptHeader =
            "-- For an empty database only. An app upgrades its own database when it migrates.\n\n";

        private const string RemoveLockOfEntityFramework = "DROP TABLE IF EXISTS \"__EFMigrationsLock\"";

        public override bool SupportsSchemas => false;

        protected override StringComparison NameComparison => StringComparison.OrdinalIgnoreCase;

        // The same form as Guid.ToString() for a random id, in upper case because that is how EF Core writes an id.
        protected override string NewId =>
            "upper(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-A' || " +
            "substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6)))";

        protected override string QuoteTable(string? schema, string table) => Quote(table);

        protected override string ToId(string expression) => $"upper({expression})";

        public override void AdaptOperations(List<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier)
        {
            SqliteTableNames.RemoveSchemas(operations, earlier);
            base.AdaptOperations(operations, earlier);

            foreach (var column in operations.OfType<AlterColumnOperation>().Where(IsShorterText).ToArray())
                InsertBefore(operations, column, SqliteColumnConversion.CheckLength(column));
        }

        protected override string[]? ConvertValues(AlterColumnOperation column, Type from, Type to) =>
            SqliteColumnConversion.Create(column, from, to);

        public override void BuildTargetModel(ModelBuilder modelBuilder, IEnumerable<MigrationOperation> operations) =>
            DescribeTables(modelBuilder, operations);

        /// <summary>
        /// EF Core has no script for SQLite that looks at which migrations a database has, so its migrator does it. The
        /// lock is our own: the one of EF Core is a row, which stays when an app is killed, and version 8 has none.
        /// </summary>
        public override async Task MigrateAsync(DbContext context, ILogger logger, CancellationToken cancellationToken = default)
        {
            var creator = context.GetService<IRelationalDatabaseCreator>();
            if (!await creator.ExistsAsync(cancellationToken))
                await creator.CreateAsync(cancellationToken);

            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                var connection = (SqliteConnection)context.Database.GetDbConnection();
                using var migrationLock = await SqliteMigrationLock.AcquireAsync(connection, logger, cancellationToken);

                await context.Database.ExecuteSqlRawAsync(RemoveLockOfEntityFramework, cancellationToken);
                await context.GetService<IMigrator>().MigrateAsync(null, cancellationToken);
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }

        /// <summary>
        /// Generates a script for an <b>empty</b> database. Use <see cref="MigrateAsync"/> to upgrade one with tables in it.
        /// </summary>
        public override string GenerateScript(DbContext context, MigrationsSqlGenerationOptions options) =>
            ScriptHeader + base.GenerateScript(context, options & ~MigrationsSqlGenerationOptions.Idempotent);

        protected override void AdaptColumn(ColumnOperation column)
        {
            base.AdaptColumn(column);

            // Kept as a number of ticks, because EF Core cannot compare a time that is kept as text.
            if (Unwrap(column.ClrType) == typeof(TimeSpan))
                column.ClrType = typeof(long);
        }

        private static bool IsShorterText(AlterColumnOperation column) =>
            column.ClrType == typeof(string) && column.OldColumn.ClrType == typeof(string) &&
            column.MaxLength < (column.OldColumn.MaxLength ?? int.MaxValue);

        private static Type Unwrap(Type type) => Nullable.GetUnderlyingType(type) ?? type;
    }
}
