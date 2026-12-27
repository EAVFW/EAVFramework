#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

namespace EAVFramework.Endpoints
{
    internal static class ExecuteOnceExtensions
    {
        /// <summary>
        /// Runs work that must not run twice, such as a save with its plugins, with a strategy that may retry.
        /// Connecting to the database is retried; when the work itself fails, the caller gets the exception.
        /// </summary>
        public static async Task<TResult> ExecuteOnceAsync<TResult>(this IExecutionStrategy strategy, DbContext context, Func<Task<TResult>> work)
        {
            if (!strategy.RetriesOnFailure)
                return await strategy.ExecuteAsync(work);

            await strategy.ExecuteAsync(() => context.Database.OpenConnectionAsync());
            try
            {
                // A strategy retries what throws, so the exception is taken past it.
                var (result, failure) = await strategy.ExecuteAsync(() => TryAsync(work));
                failure?.Throw();

                return result!;
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }

        private static async Task<(TResult? Result, ExceptionDispatchInfo? Failure)> TryAsync<TResult>(Func<Task<TResult>> work)
        {
            try
            {
                return (await work(), null);
            }
            catch (Exception exception)
            {
                return (default, ExceptionDispatchInfo.Capture(exception));
            }
        }
    }
}
