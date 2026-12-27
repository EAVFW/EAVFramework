using System.Data.Common;
using System.Net;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using EAVFramework.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// An app may let Entity Framework retry what fails for a moment. A save and its plugins run once, so a caller is
/// never told that something was saved when it was not.
/// </summary>
public abstract class RetrySuite(DataSource source) : ConformanceSuite(source)
{
    protected override void Customize(IEAVFrameworkBuilder builder) =>
        builder.AddPlugin<InterruptPlugin, DynamicContext, DynamicEntity>(EntityPluginExecution.PostOperation, EntityPluginOperation.Create);

    protected override void Configure(DbContextOptionsBuilder options) => options
        .ReplaceService<IExecutionStrategyFactory, RetryingStrategyFactory>()
        .AddInterceptors(new FailFirstSaveConnection());

    [TestMethod]
    public async Task ConnectingIsRetried()
    {
        var name = Unique("connect");

        await Client.CreateAsync("Categories", new { name });

        Assert.AreEqual(1, await CountAsync(name));
    }

    [TestMethod]
    public async Task ASaveThatIsInterruptedIsAFailure()
    {
        var name = Unique("interrupt");

        var response = await Client.PostAsync("Categories", new { name });

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.Status, response.Body);
        Assert.AreEqual(nameof(InterruptedException), response.Json.Value<string>("exception"));
        Assert.AreEqual(0, await CountAsync(name));
    }

    private async Task<int> CountAsync(string name) =>
        (await Client.QueryAsync("Categories", $"$filter=name eq '{name}'")).Items.Count;

    /// <summary>What a network does now and then.</summary>
    private sealed class InterruptedException() : Exception("The connection was interrupted.");

    private sealed class InterruptPlugin() : NamedRecordPlugin("interrupt")
    {
        protected override Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, IHaveName record) =>
            throw new InterruptedException();
    }

    private sealed class RetryingStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
    {
        public IExecutionStrategy Create() => new RetryingStrategy(dependencies);
    }

    private sealed class RetryingStrategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, maxRetryCount: 3, maxRetryDelay: TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is InterruptedException;
    }

    /// <summary>Fails the first connection for a save of a record whose name starts with "connect".</summary>
    private sealed class FailFirstSaveConnection : DbConnectionInterceptor
    {
        private bool failed;

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (failed || eventData.Context?.ChangeTracker.Entries()
                .Any(entry => entry.Entity is IHaveName { Name: { } name } && name.StartsWith("connect", StringComparison.Ordinal)) != true)
                return new(result);

            failed = true;
            throw new InterruptedException();
        }
    }
}
