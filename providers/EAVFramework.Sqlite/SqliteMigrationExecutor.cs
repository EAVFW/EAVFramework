using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

#pragma warning disable EF1001 // EF Core has no public class that runs the commands of a migration.

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// Runs a migration in one transaction, together with its row in the history, so that an app that stops leaves all
    /// of it or nothing. SQLite switches foreign keys off and on outside a transaction only, and EF Core commits half a
    /// migration to do that when it creates a table again. Here they are off during the whole migration.
    /// </summary>
#if NET9_0_OR_GREATER
    internal sealed class SqliteMigrationExecutor(IExecutionStrategy executionStrategy) : MigrationCommandExecutor(executionStrategy)
    {
        public override async Task<int> ExecuteNonQueryAsync(IReadOnlyList<MigrationCommand> migrationCommands, IRelationalConnection connection,
            MigrationExecutionState executionState, bool commitTransaction, IsolationLevel? isolationLevel = null,
            CancellationToken cancellationToken = default)
        {
            if (!migrationCommands.Any(SwitchesForeignKeys))
                return await base.ExecuteNonQueryAsync(migrationCommands, connection, executionState, commitTransaction, isolationLevel, cancellationToken);

            // The migrations before this one share a transaction.
            if (executionState.Transaction is { } earlier)
            {
                await earlier.CommitAsync(cancellationToken);
                await earlier.DisposeAsync();
                executionState.Transaction = null;
            }

            await ExecuteInOneTransactionAsync(migrationCommands, connection, cancellationToken);
            executionState.AnyOperationPerformed = true;
            return 0;
        }
#else
    internal sealed class SqliteMigrationExecutor : MigrationCommandExecutor
    {
        public override Task ExecuteNonQueryAsync(IEnumerable<MigrationCommand> migrationCommands, IRelationalConnection connection,
            CancellationToken cancellationToken = default)
        {
            var commands = migrationCommands.ToList();

            return commands.Any(SwitchesForeignKeys)
                ? ExecuteInOneTransactionAsync(commands, connection, cancellationToken)
                : base.ExecuteNonQueryAsync(commands, connection, cancellationToken);
        }
#endif

        private static bool SwitchesForeignKeys(MigrationCommand command) =>
            command.TransactionSuppressed && command.CommandText.StartsWith("PRAGMA foreign_keys", StringComparison.Ordinal);

        private static async Task ExecuteInOneTransactionAsync(IReadOnlyList<MigrationCommand> commands, IRelationalConnection connection,
            CancellationToken cancellationToken)
        {
            await connection.OpenAsync(cancellationToken);
            try
            {
                await commands.First(SwitchesForeignKeys).ExecuteNonQueryAsync(connection, null, cancellationToken);
                try
                {
                    await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                    foreach (var command in commands.Where(command => !SwitchesForeignKeys(command)))
                        await command.ExecuteNonQueryAsync(connection, null, cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
                finally
                {
                    // Also after a failure, because the driver keeps the connection for the next context.
                    await commands.Last(SwitchesForeignKeys).ExecuteNonQueryAsync(connection, null, CancellationToken.None);
                }
            }
            finally
            {
                await connection.CloseAsync();
            }
        }
    }
}
