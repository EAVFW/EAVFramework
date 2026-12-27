using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    public abstract partial class TestUserDatabaseTests
    {
        [TestMethod]
        public void ANewDatabaseLeavesACopyOfItsManifest() => Assert.AreEqual(ReadManifest(), ReadApplied());

        [TestMethod]
        public async Task ATableThatChangesWithoutANewVersionIsNotInTheCopy()
        {
            var applied = ReadApplied();
            ChangeManifest(AddNickname);

            await MigrateAsync();

            Assert.AreEqual(applied, ReadApplied());
            Assert.IsFalse(await HasNicknameAsync());
        }

        [TestMethod]
        public async Task AVersionWithoutChangesToTheTablesIsRecorded()
        {
            BeginVersion("1.0.1", manifest => manifest["entities"]!["Security Role"]!["views"] = new JObject { ["All roles"] = new JObject { ["type"] = "Master" } });
            await MigrateAsync();

            Assert.AreEqual(1L, await CountVersionsAsync("1_0_1"));
            Assert.AreEqual(ReadManifest(), ReadApplied());

            // A column in the same version comes too late.
            ChangeManifest(AddNickname);
            await MigrateAsync();
            Assert.IsFalse(await HasNicknameAsync());

            BeginVersion("1.0.2", _ => { }, keep: ReadApplied());
            await MigrateAsync();
            Assert.IsTrue(await HasNicknameAsync());
            Assert.AreEqual(1L, await CountVersionsAsync("1_0_2"));
            Assert.AreEqual(ReadManifest(), ReadApplied());
        }

        private string ManifestPath => Path.Combine(_folder.FullName, "obj", "manifest.g.json");

        private string ReadManifest() => File.ReadAllText(ManifestPath);

        protected string ReadApplied() => File.ReadAllText(Path.Combine(_folder.FullName, "obj", "manifest.applied.g.json"));

        protected Task MigrateAsync() => _database.MigrateAsync(_modelPath, _logger, CancellationToken.None);

        private void ChangeManifest(Action<JObject> change)
        {
            var manifest = JObject.Parse(ReadManifest());
            change(manifest);
            File.WriteAllText(ManifestPath, manifest.ToString());
        }

        /// <summary>Keeps the version the database has, as <c>eavfw new-version</c> does, and begins another.</summary>
        protected void BeginVersion(string version, Action<JObject> change, string? keep = null)
        {
            keep ??= ReadManifest();
            _folder.Write($"manifests/manifest.{JObject.Parse(keep)["version"]}.g.json", keep);
            ChangeManifest(manifest =>
            {
                manifest["version"] = version;
                change(manifest);
            });
        }

        protected static void AddNickname(JObject manifest)
        {
            var attributes = (JObject)manifest["entities"]!["Security Role"]!["attributes"]!;
            attributes["Nickname"] = JObject.Parse("""
                { "type": { "type": "string", "maxLength": 100 }, "schemaName": "Nickname", "logicalName": "nickname", "displayName": "Nickname" }
                """);
        }

        protected async Task<bool> HasNicknameAsync()
        {
            try
            {
                await ScalarAsync($"SELECT COUNT(r.\"Nickname\") FROM {Table("SecurityRoles")} r");
                return true;
            }
            catch (System.Data.Common.DbException)
            {
                return false;
            }
        }

        private async Task<long> CountVersionsAsync(string version) =>
            Convert.ToInt64(await ScalarAsync($"SELECT COUNT(*) FROM {Table("__MigrationsHistory")} WHERE \"MigrationId\" = 'dbo_{version}'"));
    }
}
