#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// Runs the parts of a migration script one after the other on the connection of a context.
    /// </summary>
    public static class MigrationScriptRunner
    {
        public static Task RunAsync(DbContext context, IEnumerable<string> commands, ILogger logger,
            CancellationToken cancellationToken = default) =>
            RunAsync(context, commands, logger, commandTimeout: null, cancellationToken);

        /// <param name="commandTimeout">The seconds each command may take, 0 for no limit, or null for the default of the driver.</param>
        public static async Task RunAsync(DbContext context, IEnumerable<string> commands, ILogger logger, int? commandTimeout,
            CancellationToken cancellationToken = default)
        {
            var connection = context.Database.GetDbConnection();

            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            foreach (var sql in commands)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                if (commandTimeout is int seconds)
                    command.CommandTimeout = seconds;

                try
                {
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to execute sql: {SQL}", sql);
                    throw;
                }
            }
        }
    }
}
