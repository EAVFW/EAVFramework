using System.IO;
using System.Linq;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.Extensions.Aspire.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public class SqliteBuilderTests
    {
        [TestMethod]
        public void The_dashboard_shows_the_file_from_the_AppHost_and_the_app_gets_the_full_path()
        {
            var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            try
            {
                var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
                {
                    Args = [],
                    DisableDashboard = true,
                    ProjectDirectory = folder,
                });

                var database = builder.AddSqliteDatabase("sqlite-db").Resource;

                var state = database.Annotations.OfType<ResourceSnapshotAnnotation>().Single().InitialSnapshot;
                var source = state.Properties.Single(property => property.Name == CustomResourceKnownProperties.Source);
                Assert.AreEqual(Path.Combine(".data", "sqlite-db.db"), source.Value);
                Assert.AreEqual(Path.Combine(folder, ".data", "sqlite-db.db"), database.Path);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        }
    }
}
