using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using System;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    public static class PostgreSqlBuilderExtensions
    {
        // Text without regard to case needs PostgreSQL 18, which is newer than the default image of Aspire.
        private const string ImageTag = "18.3";

        // From version 18 the image keeps each version in a folder of its own below this one.
        private const string DataPath = "/var/lib/postgresql";

        /// <summary>
        /// Keeps the data of the app in PostgreSQL. Call it before <c>WithEAVModel</c>.
        /// </summary>
        /// <param name="existingDb">A database to use. Without it, a server with a persistent data volume is added.</param>
        /// <param name="configureServer">Further configuration of the added server, like pgAdmin.</param>
        /// <param name="schema">The database schema of the model, the same as in the <c>DynamicContextOptions</c> of the app.</param>
        /// <param name="caseInsensitive">The same as in the <c>UseEAVPostgreSql</c> of the app. Choose it before the first start.</param>
        public static IResourceBuilder<ProjectResource> WithPostgreSqlDB(
            this IResourceBuilder<ProjectResource> builder,
            IResourceBuilder<PostgresDatabaseResource>? existingDb = null,
            Action<IResourceBuilder<PostgresServerResource>>? configureServer = null,
            string serverName = "postgres",
            string databaseName = "postgres-db",
            string schema = "dbo",
            bool caseInsensitive = true) =>
            builder.WithEAVDatabase(
                existingDb ?? AddServer(builder, serverName, configureServer).AddDatabase(databaseName),
                new PostgreSqlDataSource(caseInsensitive), schema);

        private static IResourceBuilder<PostgresServerResource> AddServer(IResourceBuilder<ProjectResource> app,
            string serverName, Action<IResourceBuilder<PostgresServerResource>>? configure)
        {
            ReuseStoredPassword(app.ApplicationBuilder, serverName);

            var server = app.ApplicationBuilder
                .AddPostgres(serverName)
                .WithImageTag(ImageTag)
                .WithVolume(VolumeName(app), DataPath)
                .WithLifetime(ContainerLifetime.Persistent);

            configure?.Invoke(server);

            return server;
        }

        // The password is in the user secrets of the AppHost. A volume of another app with the same name has another
        // password, and the app would wait for ever, so the id of the secrets is a part of the name.
        private static string VolumeName(IResourceBuilder<ProjectResource> app)
        {
            var secrets = app.ApplicationBuilder.AppHostAssembly?.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId;
            var id = secrets == null ? "" : "-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secrets)))[..10].ToLowerInvariant();

            return $"{app.Resource.Name}{id}-postgres-data";
        }

        // The volume keeps the password it was created with. Aspire stores the generated password in the
        // user secrets, but reads it only in Development; anywhere else the next start would make a new one.
        private static void ReuseStoredPassword(IDistributedApplicationBuilder builder, string serverName)
        {
            var key = $"Parameters:{serverName}-password";

            if (builder.Configuration[key] != null || builder.AppHostAssembly == null)
            {
                return;
            }

            var stored = new ConfigurationBuilder().AddUserSecrets(builder.AppHostAssembly, optional: true).Build()[key];

            if (stored != null)
            {
                builder.Configuration[key] = stored;
            }
        }
    }
}
