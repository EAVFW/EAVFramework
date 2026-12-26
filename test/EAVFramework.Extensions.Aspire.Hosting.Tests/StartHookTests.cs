using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    /// <summary>
    /// Publishes a model the way an AppHost does when it starts.
    /// </summary>
    [TestClass]
    public sealed class StartHookTests : IDisposable
    {
        private readonly TestFolder _folder = new();

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            _folder.Dispose();
        }

        [TestMethod]
        public async Task AModelWithTablesEndsAsFinished()
        {
            _folder.Write("obj/manifest.g.json", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Manifests", "security.json")));

            Assert.AreEqual(KnownResourceStates.Finished, await StartAsync());
            Assert.IsTrue(File.Exists(Path.Combine(_folder.FullName, "obj", "manifest.applied.g.json")));
        }

        [TestMethod]
        public async Task AModelWithoutTablesEndsAsFailed()
        {
            _folder.Write("obj/manifest.g.json", "{ \"entities\": ");

            Assert.AreEqual(KnownResourceStates.FailedToStart, await StartAsync());
            Assert.IsFalse(File.Exists(Path.Combine(_folder.FullName, "obj", "manifest.applied.g.json")));
        }

        private async Task<string?> StartAsync()
        {
            var builder = DistributedApplication.CreateBuilder([]);
            var database = new SqliteDatabaseResource("sqlite-db", Path.Combine(_folder.FullName, "app.db"));
            var model = builder.AddEAVFWModel("model")
                .WithAnnotation(new EAVFWModelMetadataAnnotation(Path.Combine(_folder.FullName, "Model.csproj")))
                .WithAnnotation(new TargetDatabaseResourceAnnotation(database, new SqliteDataSource())
                {
                    InitialEmail = "admin@example.test",
                    InitialIdentity = Guid.NewGuid(),
                    InitialUsername = "Admin Example",
                    UserPrincipalName = "AdminExample",
                });

            await using var application = builder.Build();
            var hook = ActivatorUtilities.CreateInstance<PublishEAVFWProjectLifecycleHook>(application.Services);
            await hook.BeforeStartAsync(new DistributedApplicationModel(builder.Resources));
            await hook.Publishing;

            application.Services.GetRequiredService<ResourceNotificationService>().TryGetCurrentState(model.Resource.Name, out var state);
            return state?.Snapshot.State?.Text;
        }
    }
}
