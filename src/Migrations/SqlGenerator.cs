using EAVFramework;
using EAVFramework.DataSources;
using EAVFramework.DataSources.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Semver;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.SDK.Migrations
{
    public class MigrationResult
    {
        public ManifestDefinition Model { get; set; }
        public string SQL { get; set; }
        public string Permissions { get; set; }

    }
    public class SQLMigrationGenerator
    {
        private readonly IParameterGenerator _parameterGenerator;
        private readonly IManifestPermissionGenerator manifestPermissionGenerator;

        public SQLMigrationGenerator(IParameterGenerator parameterGenerator,IManifestPermissionGenerator manifestPermissionGenerator)
        {
            _parameterGenerator = parameterGenerator;
            this.manifestPermissionGenerator = manifestPermissionGenerator;
        }

        public static string GetCombinedFileHash(IEnumerable<string> filenames)
        {
            using (var sha256 = SHA256.Create())
            {
                foreach (var filename in filenames)
                {
                    if (File.Exists(filename))
                    {
                        using (var stream = File.OpenRead(filename))
                        {
                            var buffer = new byte[8192];
                            int bytesRead;
                            while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                sha256.TransformBlock(buffer, 0, bytesRead, buffer, 0);
                            }
                        }
                    }
                    else
                    {
                        throw new FileNotFoundException($"File not found: {filename}");
                    }
                }

                // Finalize the hash computation
                sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return BitConverter.ToString(sha256.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// Some tools, such as sqlcmd, turn this off, and SQL Server then refuses the unique indexes with a condition.
        /// It is on already for a connection from .NET.
        /// </summary>
        private const string SqlServerSettings = "SET QUOTED_IDENTIFIER ON;\n";

        /// <summary>
        /// Generates the scripts for SQL Server.
        /// </summary>
        public async Task<MigrationResult> GenerateSQL(string projectPath, bool shouldGeneratePermissions, string systemEntity,
            Action<SqlServerDbContextOptionsBuilder> extend=null)
        {
            var result = GenerateSchema(SqlServerDataSource.Instance, projectPath,
                (options, schema) => options.UseEAVSqlServer("dummy", schema, extend));
            result.SQL = SqlServerSettings + "GO\n\n" + result.SQL;

            if (shouldGeneratePermissions)
                result.Permissions = SqlServerSettings + "GO\n\n" + await InitializeSystemAdministrator(result.Model, systemEntity);

            return result;
        }

        /// <summary>
        /// Generates the scripts for a data source.
        /// </summary>
        public async Task<MigrationResult> GenerateSQL(IEAVDataSource dataSource, string projectPath, bool shouldGeneratePermissions, string systemEntity)
        {
            var result = GenerateSchema(dataSource, projectPath,
                (options, schema) => dataSource.Configure(options, connectionString: null, schema));

            if (shouldGeneratePermissions)
                result.Permissions = await dataSource.Schema.CreatePermissionGenerator(_parameterGenerator)
                    .CreateInitializationScript(result.Model, systemEntity);

            return result;
        }

        private MigrationResult GenerateSchema(IEAVDataSource dataSource, string projectPath, Action<DbContextOptionsBuilder, string> configure)
        {
            var schema = _parameterGenerator.GetParameter("DBSchema",false);// "$(DBSchema)";
            var definition = JsonSerializer.Deserialize<ManifestDefinition>(File.ReadAllText(Path.Combine(projectPath, "obj", "manifest.g.json")));
            var model = JToken.Parse(File.ReadAllText(Path.Combine(projectPath, "obj", "manifest.g.json")));
            var models = Directory.Exists(Path.Combine(projectPath, "manifests")) ? Directory.EnumerateFiles(Path.Combine(projectPath, "manifests"), "manifest.*.g.json")
                .Select(file => JToken.Parse(File.ReadAllText(file)))
                .OrderByDescending(k => Semver.SemVersion.Parse(k.SelectToken("$.version").ToString(), Semver.SemVersionStyles.Strict), SemVersion.SortOrderComparer)
                .ToArray() : Array.Empty<JToken>();

            //var inputHash = GetCombinedFileHash((Directory.Exists(Path.Combine(projectPath, "manifests")) ? Directory.EnumerateFiles(Path.Combine(projectPath, "manifests"))
            //    .Select(file => file)
            //    .OrderByDescending(k => k)
            //    .ToArray() : Array.Empty<string>()).Concat(new[] { Path.Combine(projectPath, "obj", "manifest.g.json") }));

            var optionsBuilder = new DbContextOptionsBuilder<DynamicContext>();
            configure(optionsBuilder, schema);
         
            optionsBuilder.EnableSensitiveDataLogging();

            optionsBuilder.EnableDetailedErrors();

            var ctx = new DynamicContext(optionsBuilder.Options, Microsoft.Extensions.Options.Options.Create(
                 new EAVFramework.DynamicContextOptions
                 {
                     Manifests = new[] { model }.Concat(models).ToArray(),
                     Schema = schema,
                     EnableDynamicMigrations = true,
                     Namespace = "EAVFW.Extensions.Manifest",
                     // DTOAssembly = typeof(ApplicationExtensions).Assembly,
                     // DTOBaseClasses = new[] { typeof(BaseOwnerEntity<Model.Identity>), typeof(BaseIdEntity<Model.Identity>), typeof(KeyValueEntity<Model.Identity>) }
                 }),
                 new MigrationManager(NullLogger<MigrationManager>.Instance, Microsoft.Extensions.Options.Options.Create(new MigrationManagerOptions()
                 {
                     SkipValidateSchemaNameForRemoteTypes = true,
                     Schema = schema,
                     Namespace = "EAVFW.Extensions.Manifest",
                 }), new DynamicCodeServiceFactory())
                 , NullLogger<DynamicContext>.Instance);

            var sql = dataSource.Schema.GenerateScript(ctx, MigrationsSqlGenerationOptions.Idempotent| MigrationsSqlGenerationOptions.NoTransactions | MigrationsSqlGenerationOptions.Default);

            return new MigrationResult { Model = definition, SQL = sql };
        }
        public async Task<string> InitializeSystemAdministrator(ManifestDefinition model, string systemUserEntity)
        {
            //TODO : Fix such this is only done if security package is installed.

            var sb = await manifestPermissionGenerator.CreateInitializationScript(model, systemUserEntity);

            return sb;

        }


    }
}
