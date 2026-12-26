using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Sqlite.Migrations.Internal;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

#pragma warning disable EF1001 // Only this internal class knows how to keep the history in SQLite.

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// EF Core looks up an applied migration by its key, which starts with a number, but the history has its id, like
    /// <c>dbo_1_0_0</c>. Without a translation every migration would run again.
    /// </summary>
    internal sealed class SqliteMigrationHistory(HistoryRepositoryDependencies dependencies, IMigrationsAssembly migrations)
        : SqliteHistoryRepository(dependencies)
    {
        public override IReadOnlyList<HistoryRow> GetAppliedMigrations() => UseKeys(base.GetAppliedMigrations());

        public override async Task<IReadOnlyList<HistoryRow>> GetAppliedMigrationsAsync(CancellationToken cancellationToken = default) =>
            UseKeys(await base.GetAppliedMigrationsAsync(cancellationToken));

        private IReadOnlyList<HistoryRow> UseKeys(IReadOnlyList<HistoryRow> applied)
        {
            var keys = migrations.Migrations.ToDictionary(
                migration => migration.Value.GetCustomAttribute<MigrationAttribute>()!.Id, migration => migration.Key);

            return applied.Select(row => new HistoryRow(keys.GetValueOrDefault(row.MigrationId, row.MigrationId), row.ProductVersion)).ToList();
        }
    }
}
