using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using System;

namespace EAVFramework.DataSources.PostgreSql
{
    public static class PostgreSqlDataSourceExtensions
    {
        /// <summary>
        /// Keeps the data of the context in PostgreSQL.
        /// </summary>
        /// <param name="schema">The database schema of the migrations history table.</param>
        /// <param name="configure">Further settings of the EF Core provider.</param>
        /// <param name="caseInsensitive">
        /// Compares and sorts text without regard to upper and lower case, as SQL Server does. Needs PostgreSQL 18.
        /// </param>
        public static DbContextOptionsBuilder UseEAVPostgreSql(this DbContextOptionsBuilder options, string? connectionString,
            string schema, Action<NpgsqlDbContextOptionsBuilder>? configure = null, bool caseInsensitive = true)
        {
            if (caseInsensitive)
                options.ReplaceService<IRelationalSqlTranslatingExpressionVisitorFactory, PostgreSqlSqlTranslatingExpressionVisitorFactory>();

            return options
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__MigrationsHistory", schema);
                    configure?.Invoke(npgsql);
                })
                .ReplaceService<IHistoryRepository, PostgreSqlMigrationHistory>()
                .ReplaceService<IQuerySqlGeneratorFactory, PostgreSqlQuerySqlGeneratorFactory>()
                .UseEAVDataSource(new PostgreSqlDataSource(caseInsensitive));
        }
    }
}
