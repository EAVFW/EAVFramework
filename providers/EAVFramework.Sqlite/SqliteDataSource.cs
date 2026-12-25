using Microsoft.EntityFrameworkCore;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// SQLite, through the EF Core provider Microsoft.EntityFrameworkCore.Sqlite.
    /// </summary>
    public sealed record SqliteDataSource : IEAVDataSource
    {
        private static readonly SqliteSchema SharedSchema = new();
        private static readonly SqliteRuntime SharedRuntime = new();

        public string Name => "Sqlite";

        public string ProviderName => "Microsoft.EntityFrameworkCore.Sqlite";

        public DataSourceSchema Schema => SharedSchema;

        public DataSourceRuntime Runtime => SharedRuntime;

        public void Configure(DbContextOptionsBuilder options, string? connectionString, string schema) =>
            options.UseEAVSqlite(connectionString, schema);
    }
}
