#nullable enable

using Microsoft.EntityFrameworkCore;

namespace EAVFramework.DataSources.SqlServer
{
    /// <summary>
    /// Microsoft SQL Server and Azure SQL, the source the generated migrations are written for.
    /// </summary>
    public sealed class SqlServerDataSource : IEAVDataSource
    {
        public static SqlServerDataSource Instance { get; } = new();

        private SqlServerDataSource()
        {
        }

        public string Name => "SqlServer";

        public string ProviderName => "Microsoft.EntityFrameworkCore.SqlServer";

        public DataSourceSchema Schema { get; } = new SqlServerSchema();

        public DataSourceRuntime Runtime { get; } = new SqlServerRuntime();

        public void Configure(DbContextOptionsBuilder options, string? connectionString, string schema) =>
            options.UseEAVSqlServer(connectionString, schema);
    }
}
