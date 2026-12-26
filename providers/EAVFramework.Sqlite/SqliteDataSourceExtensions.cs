using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System;

namespace EAVFramework.DataSources.Sqlite
{
    public static class SqliteDataSourceExtensions
    {
        /// <summary>
        /// Keeps the data of the context in SQLite.
        /// </summary>
        /// <param name="schema">Not used: SQLite has no schemas.</param>
        /// <param name="configure">Further settings of the EF Core provider.</param>
        public static DbContextOptionsBuilder UseEAVSqlite(this DbContextOptionsBuilder options, string? connectionString,
            string schema, Action<SqliteDbContextOptionsBuilder>? configure = null) =>
            options
                .UseSqlite(connectionString, sqlite =>
                {
                    sqlite.MigrationsHistoryTable("__MigrationsHistory");
                    configure?.Invoke(sqlite);
                })
                .ReplaceService<IHistoryRepository, SqliteMigrationHistory>()
                .ReplaceService<IMigrationCommandExecutor, SqliteMigrationExecutor>()
                .UseEAVDataSource(new SqliteDataSource());
    }
}
