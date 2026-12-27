using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public sealed class TestUserBuilderTests : IDisposable
    {
        private const string OneUser = """[{ "name": "Dev Example", "email": "dev@example.test", "jobTitle": "Developer", "roles": ["Sales"] }]""";

        private readonly TestFolder _folder = new();

        public void Dispose() => _folder.Dispose();

        [TestMethod]
        public void TheAppHostGetsTheUsersOfTheFile()
        {
            var user = Read(OneUser).Single();

            Assert.AreEqual("Dev Example", user.Name);
            Assert.AreEqual("dev@example.test", user.Email);
            Assert.AreEqual("Developer", user.JobTitle);
            CollectionAssert.AreEqual(new[] { "Sales" }, user.Roles.ToArray());
        }

        [TestMethod]
        public void NameAndEmailAreEnough()
        {
            var user = Read("""
                [
                  // A comment, and a comma at the end.
                  { "name": "Dev Example", "email": "dev@example.test" },
                ]
                """).Single();

            Assert.AreEqual("Test user", user.JobTitle);
            Assert.AreEqual(0, user.Roles.Count);
        }

        [TestMethod]
        public void TheFileCanBeEmpty() => Assert.AreEqual(0, Read("[]").Count);

        [DataTestMethod]
        [DataRow("""[{ "email": "dev@example.test" }]""", "User number 1 has no name")]
        [DataRow("""[{ "name": "Dev Example" }]""", "'Dev Example' has no valid email")]
        [DataRow("""[{ "name": "Dev Example", "email": "dev" }]""", "'Dev Example' has no valid email")]
        [DataRow("""[{ "name": "A", "email": "dev@example.test" }, { "name": "B", "email": "DEV@example.test" }]""", "is there 2 times")]
        [DataRow("""[{ "name": "Dev Example", "email": "dev@example.test", "role": "Sales" }]""", "role")]
        [DataRow("""[{ "name": "Dev Example", "email": "dev@example.test", "roles": [" "] }]""", "a role without a name")]
        [DataRow("""{ "users": [] }""", "It must be a list of users")]
        [DataRow("", "It must be a list of users")]
        public void AMistakeInTheFileIsExplained(string content, string message)
        {
            var exception = Assert.ThrowsException<DistributedApplicationException>(() => Read(content));

            StringAssert.Contains(exception.Message, message);
            StringAssert.Contains(exception.Message, "testusers.json");
        }

        [TestMethod]
        public void AMissingFileIsExplained()
        {
            var exception = Assert.ThrowsException<DistributedApplicationException>(() => Run().ReadTestUsers());

            StringAssert.Contains(exception.Message, "does not exist");
        }

        [TestMethod]
        public void TheModelFindsTheUsersOfTheAppThatWaitsForIt()
        {
            var builder = Run();
            var model = builder.AddResource(new EAVFWModelProjectResource("model"));
            var other = builder.AddResource(new EAVFWModelProjectResource("other-model"));
            builder.AddResource(new ProjectResource("app")).WithTestUsers([User]).WaitForCompletion(model);

            Assert.AreEqual(User, Find(builder, model).Single());
            Assert.AreEqual(0, Find(builder, other).Length);
        }

        [TestMethod]
        public void PublishingHasNoTestUsers() => AssertNoTestUsers(Create("--environment", "Development", "--operation", "publish"));

        [TestMethod]
        public void OtherEnvironmentsHaveNoTestUsers() => AssertNoTestUsers(Create("--environment", "Production"));

        // There is no file, so a call that reads it would fail.
        private static void AssertNoTestUsers(IDistributedApplicationBuilder builder)
        {
            var model = builder.AddResource(new EAVFWModelProjectResource("model"));
            builder.AddResource(new ProjectResource("app")).WithTestUsers([User]).WaitForCompletion(model);

            Assert.AreEqual(0, builder.ReadTestUsers().Count);
            Assert.AreEqual(0, Find(builder, model).Length);
        }

        private static TestUser User { get; } = new("Dev Example", "dev@example.test", "Developer", []);

        private static TestUser[] Find(IDistributedApplicationBuilder builder, IResourceBuilder<EAVFWModelProjectResource> model) =>
            TestUsersAnnotation.Find(new DistributedApplicationModel(builder.Resources), model.Resource).ToArray();

        private System.Collections.Generic.IReadOnlyList<TestUser> Read(string content) =>
            Run().ReadTestUsers(_folder.Write("testusers.json", content));

        private static IDistributedApplicationBuilder Run() => Create("--environment", "Development");

        private static IDistributedApplicationBuilder Create(params string[] args) => DistributedApplication.CreateBuilder(args);
    }
}
