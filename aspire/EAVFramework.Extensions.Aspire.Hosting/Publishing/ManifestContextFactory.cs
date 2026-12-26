#nullable enable

using EAVFramework.DataSources;
using EAVFramework.Shared;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using Semver;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// Opens a context for the manifest of a model project, with its earlier versions.
    /// </summary>
    internal sealed class ManifestContextFactory(string projectDirectory)
    {
        private const string Namespace = "EAVFW.Extensions.Manifest";

        private readonly string _manifestPath = Path.Combine(projectDirectory, "obj", "manifest.g.json");
        private readonly string _earlierPath = Path.Combine(projectDirectory, "manifests");

        public ManifestDefinition ReadDefinition() =>
            JsonSerializer.Deserialize<ManifestDefinition>(File.ReadAllText(_manifestPath))
                ?? throw new InvalidOperationException($"'{_manifestPath}' is empty.");

        public DynamicContext Create(IEAVDataSource dataSource, string connectionString, string schema)
        {
            var options = new DbContextOptionsBuilder<DynamicContext>();
            dataSource.Configure(options, connectionString, schema);

            var manager = new MigrationManager(NullLogger<MigrationManager>.Instance, Options.Create(new MigrationManagerOptions
            {
                SkipValidateSchemaNameForRemoteTypes = true,
                Schema = schema,
                Namespace = Namespace,
            }), new DynamicCodeServiceFactory());

            return new DynamicContext(options.Options, Options.Create(new DynamicContextOptions
            {
                Manifests = ReadManifests(),
                Schema = schema,
                EnableDynamicMigrations = true,
                Namespace = Namespace,
            }), manager, NullLogger<DynamicContext>.Instance);
        }

        private JToken[] ReadManifests()
        {
            var earlier = Directory.Exists(_earlierPath) ? Directory.EnumerateFiles(_earlierPath, "manifest.*.g.json") : [];

            return earlier
                .Select(Read)
                .OrderByDescending(m => SemVersion.Parse((string)m.SelectToken("$.version")!, SemVersionStyles.Strict),
                    SemVersion.SortOrderComparer)
                .Prepend(Read(_manifestPath))
                .ToArray();
        }

        private static JToken Read(string path) => JToken.Parse(File.ReadAllText(path));
    }
}
