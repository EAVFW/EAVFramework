#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System;

namespace EAVFramework.DataSources.SqlServer
{
    public static class SqlServerDataSourceExtensions
    {
        /// <summary>
        /// Keeps the data of the context in SQL Server.
        /// </summary>
        /// <param name="schema">The database schema of the migrations history table.</param>
        /// <param name="configure">Further settings of the EF Core provider.</param>
        public static DbContextOptionsBuilder UseEAVSqlServer(this DbContextOptionsBuilder options, string? connectionString,
            string schema, Action<SqlServerDbContextOptionsBuilder>? configure = null) =>
            options
                .UseSqlServer(connectionString, sqlServer =>
                {
                    sqlServer.MigrationsHistoryTable("__MigrationsHistory", schema);
                    configure?.Invoke(sqlServer);
                })
                .UseEAVDataSource(SqlServerDataSource.Instance);
    }
}
