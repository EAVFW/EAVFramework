#nullable enable

using EAVFramework.DataSources.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EAVFramework.DataSources
{
    public static class DataSourceExtensions
    {
        /// <summary>
        /// Tells the framework which data source the context uses, and connects the migrations of the manifest.
        /// Called by the <c>UseEAV…</c> method of each source, next to the EF Core provider itself.
        /// </summary>
        public static DbContextOptionsBuilder UseEAVDataSource(this DbContextOptionsBuilder options, IEAVDataSource dataSource)
        {
            ((IDbContextOptionsBuilderInfrastructure)options).AddOrUpdateExtension(new DataSourceOptionsExtension(dataSource));

            return options
                .ReplaceService<IMigrationsAssembly, DbSchemaAwareMigrationAssembly>()
                .ReplaceService<IModelCacheKeyFactory, DynamicContextModelCacheKeyFactory>();
        }

        /// <summary>The data source of the context; SQL Server when none was chosen.</summary>
        public static IEAVDataSource GetDataSource(this DbContext context) =>
            context.GetService<IDbContextOptions>().GetDataSource();

        internal static IEAVDataSource GetDataSource(this IDbContextOptions options) =>
            options.FindExtension<DataSourceOptionsExtension>()?.DataSource ?? SqlServerDataSource.Instance;
    }
}
