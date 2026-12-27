using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;

#pragma warning disable EF1001 // Only this internal class knows how to keep the history in PostgreSQL.

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// Looks whether the history is there before it creates it. <c>IF NOT EXISTS</c> asks for the right to create it
    /// first, and the role of an app with nothing to migrate may only read and write rows.
    /// </summary>
    internal sealed class PostgreSqlMigrationHistory(HistoryRepositoryDependencies dependencies) : NpgsqlHistoryRepository(dependencies)
    {
        public override string GetCreateIfNotExistsScript()
        {
            var table = PortableSchema.Quote(TableName);
            var name = TableSchema == null ? table : $"{PortableSchema.Quote(TableSchema)}.{table}";

            return $"""
                DO $history$
                BEGIN
                    IF to_regclass('{name.Replace("'", "''")}') IS NULL THEN
                        {GetCreateScript().Trim().ReplaceLineEndings("\n        ")}
                    END IF;
                END $history$;

                """;
        }
    }
}
