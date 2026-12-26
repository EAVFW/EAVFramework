using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources.Sqlite;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    public static class SqliteBuilderExtensions
    {
        /// <summary>
        /// Keeps the data of the app in a SQLite file. Call it before <c>WithEAVModel</c>.
        /// </summary>
        /// <param name="path">The file, relative to the AppHost. Without it, <c>.data/{databaseName}.db</c>.</param>
        /// <param name="schema">The same as in the <c>DynamicContextOptions</c> of the app. The names of the migrations start with it.</param>
        public static IResourceBuilder<ProjectResource> WithSqliteDB(this IResourceBuilder<ProjectResource> builder,
            string databaseName = "sqlite-db", string? path = null, string schema = "dbo") =>
            builder.WithEAVDatabase(builder.ApplicationBuilder.AddSqliteDatabase(databaseName, path), new SqliteDataSource(), schema);

        /// <summary>Adds a SQLite file as a resource.</summary>
        /// <param name="path">The file, relative to the AppHost. Without it, <c>.data/{name}.db</c>.</param>
        public static IResourceBuilder<SqliteDatabaseResource> AddSqliteDatabase(this IDistributedApplicationBuilder builder,
            string name, string? path = null)
        {
            var file = Path.GetFullPath(path ?? Path.Combine(".data", $"{name}.db"), builder.AppHostDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);

            // The dashboard shows the path from the AppHost: the end of a full path does not fit there.
            // On Windows the file can be on another drive, and then this is still the full path.
            var shown = Path.GetRelativePath(builder.AppHostDirectory, file);

            return builder.AddResource(new SqliteDatabaseResource(name, file))
                .ExcludeFromManifest()
                .WithInitialState(new CustomResourceSnapshot
                {
                    ResourceType = "SQLite",
                    State = KnownResourceStates.Running,
                    Properties = [new(CustomResourceKnownProperties.Source, shown)],
                });
        }
    }
}
