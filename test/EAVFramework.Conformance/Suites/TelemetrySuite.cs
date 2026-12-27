using System.Collections.Concurrent;
using System.Diagnostics;
using EAVFramework.Conformance.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>
/// The SQL of the framework goes through Entity Framework, which reports it in the same way on every data source.
/// Instrumentation of Entity Framework for OpenTelemetry listens to these events.
/// </summary>
public abstract class TelemetrySuite(DataSource source) : ConformanceSuite(source)
{
    [TestMethod]
    public async Task TheCommandsOfARequestAreReported()
    {
        var name = Unique("telemetry");
        var providers = new ConcurrentBag<string?>();

        using var all = DiagnosticListener.AllListeners.Subscribe(new Observer<DiagnosticListener>(listener =>
        {
            if (listener.Name == DbLoggerCategory.Name)
                listener.Subscribe(new Observer<KeyValuePair<string, object?>>(entry =>
                {
                    // Other suites run at the same time; the unique name tells which commands are of this test.
                    if (entry.Value is CommandExecutedEventData data && entry.Key == RelationalEventId.CommandExecuted.Name &&
                        data.Command.Parameters.Cast<System.Data.Common.DbParameter>().Any(parameter => Equals(parameter.Value, name)))
                        providers.Add(data.Context?.Database.ProviderName);
                }));
        }));

        await Client.CreateAsync("Categories", new { name });
        await Client.QueryAsync("Categories", $"$filter=name eq '{name}'");

        Assert.AreEqual(2, providers.Count);
        Assert.AreEqual(1, providers.Distinct().Count());
        StringAssert.Contains(providers.First(), Source.Name, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class Observer<T>(Action<T> next) : IObserver<T>
    {
        public void OnNext(T value) => next(value);

        public void OnError(Exception error)
        {
        }

        public void OnCompleted()
        {
        }
    }
}
