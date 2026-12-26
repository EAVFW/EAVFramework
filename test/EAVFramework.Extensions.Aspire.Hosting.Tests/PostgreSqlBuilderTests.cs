using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources;
using EAVFramework.DataSources.PostgreSql;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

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

        private static IResourceBuilder<ProjectResource> AddApp() =>
            DistributedApplication.CreateBuilder().AddResource(new ProjectResource("app"));

        private static IEAVDataSource GetDataSource(IResourceBuilder<ProjectResource> app) =>
            app.Resource.Annotations.OfType<EAVDatabaseAnnotation>().Single().DataSource;
    }
}
