using System.ComponentModel;
using System.Data.Common;
using System.Diagnostics;

namespace EAVFramework.Conformance.Sources;

/// <summary>
/// A database server in a Docker container with a fixed name and a random port on localhost. An existing
/// container is reused, and it is left running so that the next run starts at once.
/// </summary>
public sealed class ContainerServer(string containerName, string image, int port, params string[] environment)
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Returns the host port when the server answers on <paramref name="connect"/>.</summary>
    public async Task<int> StartAsync(Func<int, DbConnection> connect)
    {
        await EnsureRunningAsync();
        var hostPort = await FindHostPortAsync();
        await WaitUntilReadyAsync(() => connect(hostPort));
        return hostPort;
    }

    private async Task EnsureRunningAsync()
    {
        var (exitCode, state, _) = await DockerAsync("inspect", "--format", "{{.State.Running}}", containerName);
        if (exitCode == 0 && state == "true")
            return;

        if (exitCode == 0)
        {
            await RequireAsync("start", containerName);
            return;
        }

        await RequireAsync("version", "--format", "{{.Server.Version}}");

        string[] run = ["run", "--detach", "--name", containerName, "--publish", $"127.0.0.1::{port}",
            .. environment.SelectMany(variable => new[] { "--env", variable }), image];
        var (runExitCode, _, error) = await DockerAsync(run);

        // Two runs may start at the same time; the one that comes second uses the container of the first.
        if (runExitCode != 0 && !error.Contains("already in use", StringComparison.OrdinalIgnoreCase))
            throw new DataSourceUnavailableException($"docker run {image} failed: {error}");
    }

    private async Task<int> FindHostPortAsync()
    {
        var address = await RequireAsync("port", containerName, port.ToString());
        return int.Parse(address.Split('\n')[0].Split(':')[^1]);
    }

    private async Task WaitUntilReadyAsync(Func<DbConnection> connect)
    {
        var deadline = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                await using var connection = connect();
                await connection.OpenAsync();
                return;
            }
            catch (DbException) when (deadline.Elapsed < StartTimeout)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
            catch (DbException exception)
            {
                throw new DataSourceUnavailableException(
                    $"The container {containerName} did not answer within {StartTimeout}: {exception.Message}", exception);
            }
        }
    }

    private static async Task<string> RequireAsync(params string[] arguments)
    {
        var (exitCode, output, error) = await DockerAsync(arguments);
        return exitCode == 0
            ? output
            : throw new DataSourceUnavailableException($"docker {arguments[0]} failed: {error}");
    }

    private static async Task<(int ExitCode, string Output, string Error)> DockerAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, (await output).Trim(), (await error).Trim());
        }
        catch (Win32Exception exception)
        {
            throw new DataSourceUnavailableException($"Docker is not installed: {exception.Message}", exception);
        }
    }
}
