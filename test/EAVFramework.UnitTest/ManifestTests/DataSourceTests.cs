using EAVFramework.DataSources;
using EAVFramework.DataSources.SqlServer;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.UnitTest.ManifestTests
{
    [TestClass]
    public class DataSourceTests
    {
        [TestMethod]
        public void SqlServerIsTheDataSourceWhenNoneIsChosen()
        {
            using var context = CreateContext(options => options.UseSqlServer("dummy"));

            Assert.AreSame(SqlServerDataSource.Instance, context.GetDataSource());
        }

        [TestMethod]
        public void TheDataSourceSeesTheOperationsOfEarlierMigrations()
        {
            var source = new RecordingDataSource("Microsoft.EntityFrameworkCore.SqlServer");
            using var context = CreateContext(options => source.Configure(options, "dummy", "tests"));

            context.GetService<IMigrator>().GenerateScript();

            var (upgrade, earlier) = source.Migrations.First(m => m.Earlier.Length > 0);
            CollectionAssert.AreEqual(new[] { "Parties", "Customers" },
                earlier.OfType<CreateTableOperation>().Select(table => table.Name).ToArray());

            var copy = upgrade.Select(BaseTableCopy.Find).Single(found => found != null);
            Assert.AreEqual("Customers", copy.Table);
            Assert.AreEqual("Parties", copy.BaseTable);
            CollectionAssert.AreEqual(new[] { "Name", "Phone" }, copy.Columns.ToArray());
        }

        [TestMethod]
        public void MigrationsAreRefusedWhenTheDataSourceBelongsToAnotherProvider()
        {
            var source = new RecordingDataSource("Another.Provider");
            using var context = CreateContext(options => source.Configure(options, "dummy", "tests"));

            var error = Assert.ThrowsException<InvalidOperationException>(() => context.GetService<IMigrator>().GenerateScript());

            StringAssert.Contains(error.Message, "UseEAV");
        }

        [TestMethod]
        public void OnlySqliteHasNoSchemas()
        {
            Assert.IsTrue(SqlServerDataSource.Instance.Schema.SupportsSchemas);
            Assert.IsTrue(ManifestContext.Source("PostgreSql").Schema.SupportsSchemas);
            Assert.IsFalse(ManifestContext.Source("Sqlite").Schema.SupportsSchemas);
        }

        private static DynamicContext CreateContext(Action<DbContextOptionsBuilder> configure)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddCodeServices();
            services.AddDbContext<DynamicContext>(configure);
            services.AddOptions<DynamicContextOptions>().Configure(options =>
            {
                options.Manifests = new[]
                {
                    MappingStrategyTests.Manifest("1.0.1", "TPC"),
                    MappingStrategyTests.Manifest("1.0.0", "TPT")
                };
                options.Schema = "tests";
                options.EnableDynamicMigrations = true;
                options.Namespace = "DummyNamespace";
            });

            return services.BuildServiceProvider().GetRequiredService<DynamicContext>();
        }

        /// <summary>SQL Server, with a note of what it was asked to adapt.</summary>
        private sealed class RecordingDataSource(string providerName) : DataSourceSchema, IEAVDataSource
        {
            public List<(MigrationOperation[] Operations, MigrationOperation[] Earlier)> Migrations { get; } = new();

            public string Name => "Recording";

            public string ProviderName => providerName;

            public DataSourceSchema Schema => this;

            public DataSourceRuntime Runtime => SqlServerDataSource.Instance.Runtime;

            public void Configure(DbContextOptionsBuilder options, string connectionString, string schema) =>
                options.UseSqlServer(connectionString).UseEAVDataSource(this);

            public override void AdaptOperations(List<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier) =>
                Migrations.Add((operations.ToArray(), earlier.ToArray()));

            public override IManifestPermissionGenerator CreatePermissionGenerator(IParameterGenerator parameters) =>
                throw new NotSupportedException();
        }
    }
}
