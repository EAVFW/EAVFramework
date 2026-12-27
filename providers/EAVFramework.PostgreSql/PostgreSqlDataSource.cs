using Microsoft.EntityFrameworkCore;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// PostgreSQL, through the EF Core provider Npgsql.EntityFrameworkCore.PostgreSQL.
    /// </summary>
    /// <param name="CaseInsensitive">
    /// Compares and sorts text without regard to upper and lower case, as SQL Server does. Needs PostgreSQL 18.
    /// Otherwise text has the collation of the database.
    /// Choose it before the first migration: it is a property of the columns.
    /// </param>
    public sealed record PostgreSqlDataSource(bool CaseInsensitive = true) : IEAVDataSource
    {
        // Shared, so that sources that are configured alike have nothing of their own and are equal.
        private static readonly PostgreSqlSchema CaseInsensitiveSchema = new();
        private static readonly PostgreSqlSchema CaseSensitiveSchema = new(collation: null);
        private static readonly PostgreSqlRuntime CaseInsensitiveRuntime = new(caseInsensitive: true);
        private static readonly PostgreSqlRuntime CaseSensitiveRuntime = new(caseInsensitive: false);

        public string Name => "PostgreSql";

        public string ProviderName => "Npgsql.EntityFrameworkCore.PostgreSQL";

        public DataSourceSchema Schema => CaseInsensitive ? CaseInsensitiveSchema : CaseSensitiveSchema;

        public DataSourceRuntime Runtime => CaseInsensitive ? CaseInsensitiveRuntime : CaseSensitiveRuntime;

        public void Configure(DbContextOptionsBuilder options, string? connectionString, string schema) =>
            options.UseEAVPostgreSql(connectionString, schema, caseInsensitive: CaseInsensitive);
    }
}
