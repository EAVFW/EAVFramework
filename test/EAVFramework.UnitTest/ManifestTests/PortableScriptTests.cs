using EAVFramework.DataSources;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>The scripts for PostgreSQL and SQLite, compared with the files in <c>Specs</c>.</summary>
    [TestClass]
    public class PortableScriptTests
    {
        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public void AnUpgradeInThreeVersions(string source) =>
            AssertScript($"{source}/upgrade.sql", GenerateScript(source, ManifestContext.UpgradeManifests(3)));

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public void AManifestWithASecurityModel(string source) =>
            AssertScript($"{source}/manifest.oidc.sql", GenerateScript(source, ManifestContext.ReadManifest("manifest.oidc.json")));

        [DataTestMethod]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task PermissionsAndTheFirstAdministrator(string source)
        {
            var model = JsonSerializer.Deserialize<ManifestDefinition>(ManifestContext.ReadSpec("manifest.oidc.json"));

            var script = await ManifestContext.Source(source).Schema
                .CreatePermissionGenerator(new SQLClientParameterGenerator())
                .CreateInitializationScript(model, "SystemUsers");

            AssertScript($"{source}/manifest.oidc.permissions.sql", script);
        }

        private static string GenerateScript(string source, params JToken[] manifests)
        {
            var dataSource = ManifestContext.Source(source);
            using var context = ManifestContext.Create(dataSource, null, manifests);

            return dataSource.Schema.GenerateScript(context, MigrationsSqlGenerationOptions.Idempotent |
                MigrationsSqlGenerationOptions.Script | MigrationsSqlGenerationOptions.NoTransactions);
        }

        private static void AssertScript(string file, string script) =>
            MigrationAssert.AreEqual(ManifestContext.ReadSpec(file), script);
    }
}
