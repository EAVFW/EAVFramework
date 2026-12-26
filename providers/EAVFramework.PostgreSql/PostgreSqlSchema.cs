using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Logging;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <param name="collation">
    /// The collation of text columns, created with the first migration, or null for the one of the database.
    /// </param>
    internal sealed class PostgreSqlSchema(string? collation = PostgreSqlSchema.CaseInsensitiveCollation) : PortableSchema(collation)
    {
        public const string CaseInsensitiveCollation = "eav_ci";

        // LIKE does not accept a collation that ignores case before this version, and text filters use it.
        private const int FirstVersionWithCaseInsensitiveLike = 18;

        // Any number will do, as long as all apps use the same one. This is "EAVFW" in ASCII.
        private const long MigrationLock = 0x4541564657;

        // INFO reaches the app whatever the server is told to keep quiet about.
        private static readonly string TakeMigrationLock = $"""
            DO $lock$
            BEGIN
                IF NOT pg_try_advisory_xact_lock({MigrationLock}) THEN
                    RAISE INFO 'Waiting for another app that is migrating the database: %', (
                        SELECT string_agg(format('process %s of %s %s', other.pid, other.usename, other.application_name), ', ')
                        FROM pg_locks held JOIN pg_stat_activity other ON other.pid = held.pid
                        WHERE held.locktype = 'advisory' AND held.granted AND other.datname = current_database()
                            AND (held.classid::bigint << 32) + held.objid::bigint = {MigrationLock});
                    PERFORM pg_advisory_xact_lock({MigrationLock});
                END IF;
            END $lock$;
            """;

        protected override string NewId => "gen_random_uuid()";

        protected override string QuoteTable(string? schema, string table) =>
            schema == null ? Quote(table) : $"{Quote(schema)}.{Quote(table)}";

        protected override string ToId(string expression) => $"CAST({expression} AS uuid)";

        protected override string[]? ConvertValues(AlterColumnOperation column, Type from, Type to) =>
            PostgreSqlColumnConversion.Create(QuoteTable(column.Schema, column.Table), Quote(column.Name), from, to, column.Precision);

        protected override string LimitName(string name) => PostgreSqlName.Limit(name);

        public override void AdaptOperations(List<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier)
        {
            PostgreSqlName.Check(operations);
            base.AdaptOperations(operations, earlier);

            foreach (var column in operations.OfType<AlterColumnOperation>().Where(column => column.OldColumn.Collation != null))
                column.OldColumn = WithoutCollation(column.OldColumn);

            if (Collation != null && operations.Count > 0 && !earlier.Any())
                operations.Insert(0, CreateCollation(Collation));

            var schemas = operations.OfType<CreateTableOperation>().Select(table => table.Schema).OfType<string>()
                .Except(earlier.OfType<EnsureSchemaOperation>().Select(schema => schema.Name));
            operations.InsertRange(0, schemas.Select(schema => new EnsureSchemaOperation { Name = schema }).ToArray());
        }

        public override async Task MigrateAsync(DbContext context, ILogger logger, CancellationToken cancellationToken = default)
        {
            await CheckVersionAsync(context, cancellationToken);

            var connection = (NpgsqlConnection)context.Database.GetDbConnection();
            connection.Notice += LogWaiting;
            try
            {
                await base.MigrateAsync(context, logger, cancellationToken);
            }
            finally
            {
                connection.Notice -= LogWaiting;
            }

            void LogWaiting(object sender, NpgsqlNoticeEventArgs arguments)
            {
                if (arguments.Notice.InvariantSeverity == "INFO")
                    logger.LogInformation("{Notice}", arguments.Notice.MessageText);
            }
        }

        /// <summary>A migration takes the time it needs, and may wait for that of another app, unless the app has set a limit.</summary>
        protected override int? CommandTimeout(DbContext context)
        {
            if (context.Database.GetCommandTimeout() is int seconds)
                return seconds;

            var settings = new NpgsqlConnectionStringBuilder(context.Database.GetDbConnection().ConnectionString);
            return settings.Keys.Contains("Command Timeout") ? settings.CommandTimeout : 0;
        }

        /// <summary>
        /// Keeps the script as one command, and so in one transaction. A schema and a collation belong to the whole
        /// database and cannot be created by two apps at the same time, so apps that start together wait for each other.
        /// </summary>
        public override IEnumerable<string> SplitScript(string script) => new[] { $"{TakeMigrationLock}\n{script}" };

        private async Task CheckVersionAsync(DbContext context, CancellationToken cancellationToken)
        {
            if (Collation == null)
                return;

            var connection = (NpgsqlConnection)context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            if (connection.PostgreSqlVersion.Major < FirstVersionWithCaseInsensitiveLike)
                throw new NotSupportedException(
                    $"The database runs PostgreSQL {connection.PostgreSqlVersion}. Text that ignores upper and lower case " +
                    $"needs PostgreSQL {FirstVersionWithCaseInsensitiveLike} or later.");
        }

        /// <summary>
        /// PostgreSQL gives a column the collation of the database when its type changes and no collation is named, and
        /// version 8 of the EF Core provider names it only when it differs from the old one, whatever the new type is.
        /// </summary>
        private static ColumnOperation WithoutCollation(ColumnOperation column) => new AddColumnOperation
        {
            Name = column.Name,
            Table = column.Table,
            Schema = column.Schema,
            ClrType = column.ClrType,
            ColumnType = column.ColumnType,
            MaxLength = column.MaxLength,
            Precision = column.Precision,
            Scale = column.Scale,
            IsNullable = column.IsNullable,
            DefaultValue = column.DefaultValue,
            DefaultValueSql = column.DefaultValueSql,
            ComputedColumnSql = column.ComputedColumnSql,
            IsStored = column.IsStored,
            Comment = column.Comment
        };

        /// <summary>
        /// <c>IF NOT EXISTS</c> would ask for the right to create it before it looks, and the role of an app may not have that.
        /// </summary>
        private static SqlOperation CreateCollation(string name) => new()
        {
            Sql = $"""
                DO $collation$
                BEGIN
                    IF to_regcollation('{Quote(name)}') IS NULL THEN
                        CREATE COLLATION {Quote(name)} (provider = icu, locale = 'und-u-ks-level2', deterministic = false);
                    END IF;
                END $collation$;
                """
        };
    }
}
