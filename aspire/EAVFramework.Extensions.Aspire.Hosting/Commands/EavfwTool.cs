#nullable enable

using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Runs the command line tool <c>eavfw</c> that is installed in the app.
    /// </summary>
    /// <param name="command">The program, and what comes before the name of the command.</param>
    internal sealed class EavfwTool(params string[] command)
    {
        // With a tool that the app does not have, dotnet looks for a program of this name, and tells it in every language.
        private const string NameOfMissingProgram = "dotnet-eavfw";

        /// <summary>The tool at the version the app has chosen. It is found from the folder it runs in, and upwards.</summary>
        public static EavfwTool OfTheApp { get; } = new("dotnet", "eavfw");

        public async Task<EavfwToolResult> RunAsync(string name, string modelFolder, CancellationToken cancellationToken)
        {
            var start = new ProcessStartInfo(command[0], [.. command[1..], name, "--model", modelFolder])
            {
                WorkingDirectory = modelFolder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using var process = Process.Start(start)!;
            try
            {
                var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
                var errors = process.StandardError.ReadToEndAsync(cancellationToken);
                await process.WaitForExitAsync(cancellationToken);

                return Read(process.ExitCode, (await output).Trim(), (await errors).Trim());
            }
            catch
            {
                process.Kill(entireProcessTree: true);
                throw;
            }
        }

        /// <summary>
        /// The tool writes its answer to the output. What it writes to the errors besides is only of use when it has no
        /// answer, or when it says with 3 that it failed itself.
        /// </summary>
        private static EavfwToolResult Read(int exitCode, string output, string errors)
        {
            if (exitCode != 0 && (output.Contains(NameOfMissingProgram) || errors.Contains(NameOfMissingProgram)))
                return new(false, "This app does not have the tool eavfw. Run: dotnet tool install eavfw");

            var parts = new List<string>();
            if (output.Length > 0)
                parts.Add(output);
            if (errors.Length > 0 && (output.Length == 0 || exitCode is not (0 or 1 or 2)))
                parts.Add(errors);

            return new(exitCode == 0, parts.Count > 0 ? string.Join("\n\n", parts) : $"The tool eavfw ended with exit code {exitCode}.");
        }
    }

    /// <param name="Text">What to show. The first line says it in short.</param>
    internal sealed record EavfwToolResult(bool Success, string Text)
    {
        public string Summary => Text.Split('\n', 2)[0].TrimEnd();
    }
}
