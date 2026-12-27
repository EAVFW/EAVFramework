#nullable enable

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// Carries the data source in the options of a context.
    /// </summary>
    internal sealed class DataSourceOptionsExtension : IDbContextOptionsExtension
    {
        public DataSourceOptionsExtension(IEAVDataSource dataSource)
        {
            DataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
            Info = new ExtensionInfo(this);
        }

        public IEAVDataSource DataSource { get; }

        public DbContextOptionsExtensionInfo Info { get; }

        public void ApplyServices(IServiceCollection services) => DataSource.Runtime.ConfigureServices(services);

        public void Validate(IDbContextOptions options)
        {
        }

        private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
        {
            private readonly IEAVDataSource _dataSource;

            public ExtensionInfo(DataSourceOptionsExtension extension) : base(extension)
            {
                _dataSource = extension.DataSource;
            }

            public override bool IsDatabaseProvider => false;

            public override string LogFragment => $"DataSource={_dataSource.Name} ";

            public override int GetServiceProviderHashCode() => _dataSource.GetHashCode();

            public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) =>
                other is ExtensionInfo info && _dataSource.Equals(info._dataSource);

            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo) =>
                debugInfo["EAVFramework:DataSource"] = _dataSource.Name;
        }
    }
}
