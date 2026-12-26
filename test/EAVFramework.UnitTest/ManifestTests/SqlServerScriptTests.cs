using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>The scripts for SQL Server that are run by other tools, such as sqlcmd.</summary>
    [TestClass]
    public class SqlServerScriptTests
    {
        [TestMethod]
        public async Task TheScriptsSetWhatSqlcmdTurnsOff()
        {
            var project = Directory.CreateTempSubdirectory("eavfw-");
            try
            {
                Directory.CreateDirectory(Path.Combine(project.FullName, "obj"));
                File.WriteAllText(Path.Combine(project.FullName, "obj", "manifest.g.json"), ManifestContext.ReadSpec("manifest.oidc.json"));
                var parameters = new SQLClientParameterGenerator();
                var generator = new SQLMigrationGenerator(parameters, new ManifestPermissionGenerator(parameters));

                var result = await generator.GenerateSQL(project.FullName, true, "SystemUsers");

                const string setting = "SET QUOTED_IDENTIFIER ON;";
                StringAssert.StartsWith(result.Permissions, setting);
                Assert.AreEqual(1, result.Permissions.Split("GO").Length, "The permissions are one batch, for those who run them as one command.");
                Assert.AreEqual(setting, result.SQL.Split("GO")[0].Trim(), "The setting is a batch of its own.");
            }
            finally
            {
                project.Delete(recursive: true);
            }
        }
    }
}
