#nullable enable

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Logging;
using System;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Adds the commands of the tool <c>eavfw</c> as buttons in the dashboard.
    /// </summary>
    public static class EAVFWCommandBuilderExtensions
    {
        /// <summary>
        /// Adds the buttons Generate and Begin a new version. A model that is added with <c>WithEAVModel</c> or
        /// <c>AddEAVFWModel</c> has them already. The app needs the tool: <c>dotnet tool install eavfw</c>.
        /// </summary>
        /// <param name="builder">The resource that gets the buttons.</param>
        /// <param name="modelFolder">The folder with <c>manifest.json</c>, relative to the AppHost.</param>
        public static IResourceBuilder<T> WithEAVFWCommands<T>(this IResourceBuilder<T> builder, string modelFolder)
            where T : IResource
        {
            var folder = Path.GetFullPath(modelFolder, builder.ApplicationBuilder.AppHostDirectory);
            return builder.WithEAVFWCommands(() => folder, EavfwTool.OfTheApp);
        }

        /// <summary>Adds the buttons to a model, whose folder is only known when all of the model is described.</summary>
        internal static IResourceBuilder<EAVFWModelProjectResource> WithEAVFWCommands(this IResourceBuilder<EAVFWModelProjectResource> builder) =>
            builder.WithEAVFWCommands(() => Path.GetDirectoryName(builder.Resource.GetModelPath())!, EavfwTool.OfTheApp);

        internal static IResourceBuilder<T> WithEAVFWCommands<T>(this IResourceBuilder<T> builder, Func<string> modelFolder, EavfwTool tool)
            where T : IResource =>
            builder
                .WithToolCommand("generate", "Generate", modelFolder, tool, new CommandOptions
                {
                    Description = "Check the model, and make the complete manifest.",
                    IconName = "DocumentSync",
                    IsHighlighted = true,
                    Progress = new() { Title = "Generate", Message = "Checking the model, and making the complete manifest." },
                })
                .WithToolCommand("new-version", "Begin a new version", modelFolder, tool, new CommandOptions
                {
                    Description = "Keep this version of the model, and begin the next.",
                    IconName = "DocumentAdd",
                    ConfirmationMessage = "Keep this version of the model and begin the next?",
                    // Stopping it half-way would leave a version that is kept but not begun.
                    Progress = new() { Title = "Begin a new version", Message = "Keeping this version, and beginning the next.", HideCancelButton = true },
                });

        private static IResourceBuilder<T> WithToolCommand<T>(this IResourceBuilder<T> builder, string name, string displayName,
            Func<string> modelFolder, EavfwTool tool, CommandOptions options)
            where T : IResource
        {
            // An agent runs the tool itself. It would press the button without seeing the question.
            options.Visibility = ResourceCommandVisibility.UI;

            return builder.WithCommand(name, displayName, async context =>
            {
                var result = await tool.RunAsync(name, modelFolder(), context.CancellationToken);
                context.Logger.Log(result.Success ? LogLevel.Information : LogLevel.Error, "{Command}: {Answer}", displayName, result.Text);

                var answer = new CommandResultData { Value = result.Text, Format = CommandResultFormat.Text, DisplayImmediately = true };
                return result.Success ? CommandResults.Success(result.Summary, answer) : CommandResults.Failure(result.Summary, answer);
            }, options);
        }
    }
}
