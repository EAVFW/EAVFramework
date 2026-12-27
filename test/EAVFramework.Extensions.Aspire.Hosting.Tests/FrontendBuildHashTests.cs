using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public class FrontendBuildHashTests
    {
        private readonly DirectoryInfo _workspace = Directory.CreateTempSubdirectory("eavfw-");

        [TestInitialize]
        public void AddFiles()
        {
            Write("package-lock.json", "{}");
            Write("apps/Portal/src/index.ts", "export {}");
            Write("src/Models/obj/manifest.g.json", "{}");
        }

        [TestCleanup]
        public void RemoveFiles() => _workspace.Delete(recursive: true);

        [TestMethod]
        public void NothingIsBuiltAgainWhenNothingHasChanged() => Assert.AreEqual(Hash(), Hash());

        [TestMethod]
        public void OtherFilesDoNotCount()
        {
            var before = Hash();

            Write("apps/Portal/.next/routes-manifest.json", "{}");
            Write("src/Models/obj/project.assets.json", "{}");

            Assert.AreEqual(before, Hash());
        }

        [DataTestMethod]
        [DataRow("apps/Portal/src/index.ts")]
        [DataRow("src/Models/obj/manifest.g.json")]
        [DataRow("package-lock.json")]
        public void AChangeOfTheFrontendItsModelOrItsPackagesBuildsItAgain(string file)
        {
            var before = Hash();

            Write(file, "changed");

            Assert.AreNotEqual(before, Hash());
        }

        private string Hash() => FrontendBuildHash.Create(PathOf("apps/Portal"), [PathOf("src/Models")]);

        private string PathOf(string file) => Path.Combine(_workspace.FullName, file);

        private void Write(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
            File.WriteAllText(PathOf(file), text);
        }
    }
}
