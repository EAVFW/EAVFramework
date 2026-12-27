using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources.SqlServer;
using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// Publishes a model to a SQL Server database, with the generated scripts. A database that has tables is only
    /// changed when the AppHost asks for it.
    /// </summary>
    internal sealed class SqlServerModelDatabase(TargetDatabaseResourceAnnotation target,
        Action<SqlServerDbContextOptionsBuilder> configure) : ModelDatabase(target)
    {
        /// <summary>In seconds. A new server on a busy machine needs more than the 30 of the driver.</summary>
        private const int CommandTimeout = 300;

        private readonly SqlServerDatabaseResource _database = target.TargetDatabaseResource;

        public override string Name => _database.DatabaseName;

        public override void Configure(DbContextOptionsBuilder options, string connectionString) =>
            options.UseSqlServer(connectionString, x =>
            {
                x.MigrationsHistoryTable("__MigrationsHistory", target.Schema).EnableRetryOnFailure();
                configure?.Invoke(x);
            });

        protected override void ConfigureForManifest(DbContextOptionsBuilder options, string connectionString) =>
            options.UseEAVSqlServer(connectionString, target.Schema, x =>
            {
                x.UseNetTopologySuite().EnableRetryOnFailure();
                configure?.Invoke(x);
            });

        public override async Task CreateAsync(string modelProjectPath, ILogger logger, CancellationToken cancellationToken)
        {
            logger.LogInformation("Retrieving SQL Server connection string for {ServerName}", _database.Parent.Name);
            var serverConnectionString = await _database.Parent.ConnectionStringExpression.GetValueAsync(CancellationToken.None);

            // Log connection string (mask password for security)
            var sanitizedConnectionString = new SqlConnectionStringBuilder(serverConnectionString) { Password = "***" }.ConnectionString;
            logger.LogInformation("Connection string (sanitized): {ConnectionString}", sanitizedConnectionString);

            logger.LogInformation("Opening connection to SQL Server...");
            using var conn = new SqlConnection(serverConnectionString);
            await conn.OpenAsync();
            logger.LogInformation("Connection opened successfully");

            SqlCommand cmd = conn.CreateCommand();
            cmd.CommandTimeout = CommandTimeout;
            cmd.CommandText = $"""
               IF NOT EXISTS(SELECT * FROM sys.databases WHERE name = '{Name}')
               BEGIN
                 CREATE DATABASE [{Name}];
                 ALTER DATABASE [{Name}] SET RECOVERY SIMPLE;
               END
               """;

            logger.LogInformation("Executing database creation command for {DatabaseName}", Name);
            await cmd.ExecuteNonQueryAsync();
        }

        public override async Task MigrateAsync(string modelProjectPath, ILogger logger, CancellationToken cancellationToken)
        {
            logger.LogInformation("Retrieving connection string for database {DatabaseName}", Name);
            var connectionString = await _database.ConnectionStringExpression.GetValueAsync(cancellationToken);

            logger.LogInformation("Checking existing migrations count for {DatabaseName}", Name);
            var migrationCount = await GetMigrationsCountAsync(connectionString, logger);
            logger.LogInformation("Found {MigrationCount} existing migrations in {DatabaseName}", migrationCount, Name);

            // The script leaves out the versions that are in the database already.
            if (migrationCount == 0 || _database.HasAnnotationOfType<UpgradeOnStartAnnotation>())
            {
                logger.LogInformation("Bringing {DatabaseName} to the version of the model", Name);
                await DoMigrationAsync(modelProjectPath, connectionString, logger, cancellationToken);
                logger.LogInformation("Migration completed successfully for {DatabaseName}", Name);
            }
            else
            {
                logger.LogInformation("Skipping migration - {MigrationCount} migrations already exist in {DatabaseName}", migrationCount, Name);
            }
        }

        private async Task DoMigrationAsync(string modelProjectPath, string connectionString, ILogger logger, CancellationToken cancellationToken)
        {
            var manifest = AppliedManifest.Read(modelProjectPath);
            bool isNewVersion;
            await using (var context = await OpenAsync(modelProjectPath, cancellationToken))
                isNewVersion = !await HasVersionOfModelAsync(context, cancellationToken);

            logger.LogInformation("Starting DoMigrationAsync for database {DatabaseName}, Model path: {ModelPath}", Name, modelProjectPath);

            var variablegenerator = new SQLClientParameterGenerator();
            var migrator = new SQLMigrationGenerator(variablegenerator, new ManifestPermissionGenerator(variablegenerator));

            logger.LogInformation("Generating SQL migrations from manifest at {ManifestPath}", Path.GetDirectoryName(modelProjectPath));
            var sqls = await migrator.GenerateSQL(Path.GetDirectoryName(modelProjectPath), true, target.SystemUsersTableName ?? "SystemUsers",
                o =>
                {
                    o.UseNetTopologySuite();
                });
            logger.LogInformation("SQL migration generation completed");

            var replacements = new Dictionary<string, string>
            {
                ["DBName"] = Name,
                ["DBSchema"] = target.Schema,
                ["SystemAdminSecurityGroupId"] = target.InitialSystemSecurityGroupId,
                ["UserGuid"] = target.InitialIdentity.ToString(),
                ["UserName"] = target.InitialUsername ?? "Admin",
                ["UserEmail"] = target.InitialEmail,
                ["UserPrincipalName"] = target.UserPrincipalName ?? "Admin"

            };
            logger.LogInformation("Replacements configured: DBName={DBName}, DBSchema={DBSchema}, UserEmail={UserEmail}",
                replacements["DBName"], replacements["DBSchema"], replacements["UserEmail"]);

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                var files = new[] { sqls.SQL, sqls.Permissions };
                logger.LogInformation("Opening connection to database {DatabaseName}", Name);
                await conn.OpenAsync();
                logger.LogInformation("Connection opened. Processing {FileCount} SQL files", files.Length);

                int fileIndex = 0;
                foreach (var file in files)
                {
                    fileIndex++;
                    var fileType = fileIndex == 1 ? "Schema" : "Permissions";
                    logger.LogInformation("Processing {FileType} SQL file ({FileIndex}/{FileCount})", fileType, fileIndex, files.Length);

                    var cmdText = variablegenerator.DoReplacements(file, replacements);
                    var sqlBatches = cmdText.Split("GO");
                    logger.LogInformation("Found {BatchCount} SQL batches in {FileType} file", sqlBatches.Length, fileType);

                    int batchIndex = 0;
                    foreach (var sql in sqlBatches)
                    {
                        batchIndex++;
                        using var cmd = conn.CreateCommand();
                        cmd.CommandTimeout = CommandTimeout;

                        cmd.CommandText = sql.Trim();

                        if (!string.IsNullOrEmpty(cmd.CommandText))
                        {
                            logger.LogInformation("Executing {FileType} SQL batch {BatchIndex}/{BatchCount} ({Length} chars)",
                                fileType, batchIndex, sqlBatches.Length, cmd.CommandText.Length);
                            logger.LogDebug("SQL Command:\n{SQL}", cmd.CommandText);

                            var r = await cmd.ExecuteNonQueryAsync();
                            logger.LogInformation("Batch {BatchIndex} completed. Rows affected: {RowsAffected}", batchIndex, r);
                        }
                        else
                        {
                            logger.LogDebug("Skipping empty SQL batch {BatchIndex}", batchIndex);
                        }
                    }

                    // Before the permissions, because a second try would find the version in the database.
                    if (fileIndex == 1 && isNewVersion)
                        manifest.Keep(logger);
                }
            }
        }

        /// <summary>Counts the migrations in the history of the model, which is in the schema of the model.</summary>
        internal static string CountMigrationsSql(string schema)
        {
            schema ??= "dbo";

            return $"""
                IF (EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = '{schema.Replace("'", "''")}' AND TABLE_NAME = '__MigrationsHistory'))
                BEGIN
                   select count(*) from [{schema.Replace("]", "]]")}].__MigrationsHistory
                END
                ELSE
                BEGIN
                   select 0
                END
                """;
        }

        private async Task<int> GetMigrationsCountAsync(string connectionString, ILogger logger)
        {
            logger.LogInformation("Checking migrations count in database {DatabaseName}", Name);

            var migrationCount = 0;
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                logger.LogInformation("Opening connection to check migrations in {DatabaseName}", Name);
                await conn.OpenAsync();
                logger.LogInformation("Connection opened for migrations check");

                SqlCommand cmd = conn.CreateCommand();
                cmd.CommandText = CountMigrationsSql(target.Schema);
                logger.LogDebug("Executing migration count query");
                migrationCount = (int) await cmd.ExecuteScalarAsync();
                logger.LogInformation("Migration count query completed. Found {MigrationCount} migrations", migrationCount);

            }

            return migrationCount;
        }
    }
}
