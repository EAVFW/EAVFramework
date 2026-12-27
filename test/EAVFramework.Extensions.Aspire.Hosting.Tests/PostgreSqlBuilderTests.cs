using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources;
using EAVFramework.DataSources.PostgreSql;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

[assembly: UserSecretsId("the-secrets-of-the-tests")]

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public class PostgreSqlBuilderTests
    {
        [TestMethod]
        public void TextIgnoresCaseWhenTheAppHostSaysNothing()
        {
            var app = AddApp().WithPostgreSqlDB();

            Assert.AreEqual(new PostgreSqlDataSource(CaseInsensitive: true), GetDataSource(app));
        }

        [TestMethod]
        public void TheAppHostCanKeepUpperAndLowerCaseApart()
        {
            var app = AddApp().WithPostgreSqlDB(caseInsensitive: false);

            Assert.AreEqual(new PostgreSqlDataSource(CaseInsensitive: false), GetDataSource(app));
        }

        [TestMethod]
        public void TheVolumeBelongsToTheSecretsThatHaveItsPassword()
        {
            var app = AddApp().WithPostgreSqlDB();

            var server = app.ApplicationBuilder.Resources.OfType<PostgresServerResource>().Single();
            var volume = server.Annotations.OfType<ContainerMountAnnotation>().Single(mount => mount.Type == ContainerMountType.Volume);

            StringAssert.Matches(volume.Source, new("^app-[0-9a-f]{10}-postgres-data$"));
        }

        private static IResourceBuilder<ProjectResource> AddApp() =>
            DistributedApplication.CreateBuilder(new DistributedApplicationOptions
            {
                AssemblyName = typeof(PostgreSqlBuilderTests).Assembly.GetName().Name,
            }).AddResource(new ProjectResource("app"));

        private static IEAVDataSource GetDataSource(IResourceBuilder<ProjectResource> app) =>
            app.Resource.Annotations.OfType<EAVDatabaseAnnotation>().Single().DataSource;
    }
}
