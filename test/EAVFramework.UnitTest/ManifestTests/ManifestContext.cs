using EAVFramework.DataSources;
using EAVFramework.DataSources.PostgreSql;
using EAVFramework.DataSources.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>Contexts for manifests on the data sources that come in packages of their own.</summary>
    internal static class ManifestContext
    {
        public const string Schema = "tests";

        public static IEAVDataSource Source(string name) => name switch
        {
            "PostgreSql" => new PostgreSqlDataSource(),
            "Sqlite" => new SqliteDataSource(),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such data source.")
        };

        /// <param name="connectionString">The database, or null when the context only generates scripts.</param>
        /// <param name="manifests">The versions of the manifest, newest first.</param>
        public static DynamicContext Create(IEAVDataSource source, string connectionString, params JToken[] manifests) =>
            Create(source, connectionString, _ => { }, manifests);

        /// <param name="configure">Further settings of Entity Framework.</param>
        public static DynamicContext Create(IEAVDataSource source, string connectionString,
            Action<DbContextOptionsBuilder> configure, params JToken[] manifests)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddCodeServices();
            // Every context gets a model of its own, where DynamicContext has one for the whole process.
            services.AddSingleton<DynamicModelContextKey>();
            services.AddDbContext<DynamicModelContext>(options =>
            {
                source.Configure(options, connectionString, Schema);
                configure(options);
            });
            services.AddOptions<DynamicContextOptions>().Configure(options =>
            {
                options.Manifests = manifests;
                options.Schema = Schema;
                options.EnableDynamicMigrations = true;
                options.Namespace = "DummyNamespace";
            });

            return services.BuildServiceProvider().GetRequiredService<DynamicModelContext>();
        }

        /// <summary>The manifest <c>upgrade-{version}.json</c> and those before it.</summary>
        public static JToken[] UpgradeManifests(int version) =>
            Enumerable.Range(1, version).Reverse().Select(number => ReadManifest($"upgrade-{number}.json")).ToArray();

        public static JToken ReadManifest(string file) => JToken.Parse(ReadSpec(file));

        public static string ReadSpec(string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ManifestTests", "Specs", file));
    }
}
