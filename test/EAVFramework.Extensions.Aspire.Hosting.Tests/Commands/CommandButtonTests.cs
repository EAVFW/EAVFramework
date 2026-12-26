using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    /// <summary>
    /// Presses the buttons with a stand-in for the tool, on a model that has finished.
    /// </summary>
    [TestClass]
    public sealed class CommandButtonTests : IDisposable
    {
        private readonly TestFolder _folder = new();

        public void Dispose() => _folder.Dispose();

        [TestMethod]
        public void AModelHasTwoButtonsForPeopleOnly()
        {
            var model = DistributedApplication.CreateBuilder([]).AddEAVFWModel("model");

            var commands = model.Resource.Annotations.OfType<ResourceCommandAnnotation>().ToArray();

            CollectionAssert.AreEqual(new[] { "generate", "new-version" }, commands.Select(command => command.Name).ToArray());
            Assert.IsTrue(commands.All(command => command.Visibility == ResourceCommandVisibility.UI));
            Assert.IsTrue(commands[0].IsHighlighted);
            Assert.IsNull(commands[0].ConfirmationMessage);
            Assert.AreEqual("Keep this version of the model and begin the next?", commands[1].ConfirmationMessage);
        }

        [DataTestMethod]
        [DataRow("generate")]
        [DataRow("new-version")]
        public async Task TheAnswerOfTheToolIsShown(string command)
        {
            _folder.Write("output.txt", "Made the manifest, version 1.0.1 – ready\n\nNext: start the app again.\n");
            _folder.Write("errors.txt", "a library writes here");

            var result = await PressAsync(command, StandInTool.Tool);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("Made the manifest, version 1.0.1 – ready", result.Message);
            Assert.AreEqual("Made the manifest, version 1.0.1 – ready\n\nNext: start the app again.", result.Data!.Value);
            Assert.AreEqual(CommandResultFormat.Text, result.Data.Format);
            Assert.IsTrue(result.Data.DisplayImmediately);
            Assert.AreEqual($"{command}|--model|{_folder.FullName}", File.ReadAllText(Path.Combine(_folder.FullName, "arguments.txt")));
        }

        [TestMethod]
        public async Task AFindingIsAFailureWithTheWholeText()
        {
            _folder.Write("output.txt", "Not made: 1 error in the manifest.\n\nmanifest.json:48:15: error");
            _folder.Write("errors.txt", "a library writes here");
            _folder.Write("exitcode.txt", "1");

            var result = await PressAsync("generate", StandInTool.Tool);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("Not made: 1 error in the manifest.", result.Message);
            Assert.AreEqual("Not made: 1 error in the manifest.\n\nmanifest.json:48:15: error", result.Data!.Value);
        }

        [TestMethod]
        public async Task AToolThatFailsShowsItsError()
        {
            _folder.Write("output.txt", "The tool failed.");
            _folder.Write("errors.txt", "System.Exception: what happened");
            _folder.Write("exitcode.txt", "3");

            var result = await PressAsync("generate", StandInTool.Tool);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("The tool failed.\n\nSystem.Exception: what happened", result.Data!.Value);
        }

        [TestMethod]
        public async Task AToolWithoutAnAnswerShowsItsExitCode()
        {
            _folder.Write("exitcode.txt", "134");

            Assert.AreEqual("The tool eavfw ended with exit code 134.", (await PressAsync("generate", StandInTool.Tool)).Message);
        }

        // The next two run dotnet itself, so they notice when it says it in another way.

        [TestMethod]
        public async Task AnAppWithoutTheToolIsToldHowToGetIt()
        {
            var result = await PressAsync("generate", EavfwTool.OfTheApp);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("This app does not have the tool eavfw. Run: dotnet tool install eavfw", result.Message);
        }

        [TestMethod]
        public async Task AToolThatIsNotRestoredIsNamed()
        {
            _folder.Write(".config/dotnet-tools.json",
                """{ "version": 1, "isRoot": true, "tools": { "eavfw": { "version": "0.0.1-none", "commands": ["eavfw"] } } }""");

            var result = await PressAsync("generate", EavfwTool.OfTheApp);

            Assert.IsFalse(result.Success);
            StringAssert.Contains(result.Data!.Value, "dotnet tool restore");
        }

        [TestMethod]
        public async Task AnotherResourceCanHaveTheButtonsForAFolder()
        {
            var builder = DistributedApplication.CreateBuilder([]);
            var folder = Path.GetRelativePath(builder.AppHostDirectory, _folder.FullName);
            var app = builder.AddResource(new ProjectResource("app")).WithEAVFWCommands(folder);

            Assert.AreEqual(2, app.Resource.Annotations.OfType<ResourceCommandAnnotation>().Count());
            Assert.IsFalse((await PressAsync(builder, app.Resource, "generate")).Success);
        }

        private Task<ExecuteCommandResult> PressAsync(string command, EavfwTool tool)
        {
            var builder = DistributedApplication.CreateBuilder([]);
            var model = builder.AddResource(new EAVFWModelProjectResource("model")).WithEAVFWCommands(() => _folder.FullName, tool);

            return PressAsync(builder, model.Resource, command);
        }

        private static async Task<ExecuteCommandResult> PressAsync(IDistributedApplicationBuilder builder, IResource resource, string command)
        {
            await using var application = builder.Build();
            await application.Services.GetRequiredService<ResourceNotificationService>()
                .PublishUpdateAsync(resource, state => state with { State = KnownResourceStates.Finished });

            return await application.Services.GetRequiredService<ResourceCommandService>()
                .ExecuteCommandAsync(resource, command, CancellationToken.None);
        }
    }
}
