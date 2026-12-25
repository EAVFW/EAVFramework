using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>Keeps the first message of an app that waits for another one.</summary>
    internal sealed class WaitingLog : ILogger
    {
        private readonly TaskCompletionSource<string> _message = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string> Message => _message.Task;

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (formatter(state, exception) is { } message && message.Contains("Waiting"))
                _message.TrySetResult(message);
        }
    }
}
