using EAVFramework.DataSources;
using EAVFramework.DataSources.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using System;
using Microsoft.EntityFrameworkCore;
using EAVFramework.OpenTelemetry;
namespace EAVFramework.Configuration
{
    /// <summary>
    /// IdentityServer helper class for DI configuration
    /// </summary>
    public class EAVFrameworkBuilder<TContext> : IEAVFrameworkBuilder
        where TContext : DynamicContext
    {
        private string _schema;
        private string _connectionString;

        /// <summary>
        /// Initializes a new instance of the <see cref="IdentityServerBuilder"/> class.
        /// </summary>
        /// <param name="services">The services.</param>
        /// <exception cref="System.ArgumentNullException">services</exception>
        public EAVFrameworkBuilder(IServiceCollection services)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));


        }

        public EAVFrameworkBuilder(IServiceCollection services, string schema, string connectionString) : this(services)
        {
            this._schema = schema;
            this._connectionString = connectionString;
        }

        /// <summary>
        /// Adds the context on SQL Server.
        /// </summary>
        public void WithDBContext() => WithDBContext(SqlServerDataSource.Instance);

        /// <summary>
        /// Adds the context on the given data source.
        /// </summary>
        public void WithDBContext(IEAVDataSource dataSource)
        {
            Services.AddDbContext<TContext>((sp, optionsBuilder) =>
            {
                dataSource.Configure(optionsBuilder, _connectionString, _schema);
                optionsBuilder.EnableSensitiveDataLogging();
                optionsBuilder.EnableDetailedErrors();
            });

        }

        public IEAVFrameworkBuilder WithMetrics()
        {
 
            Services.AddSingleton<EAVMetrics>();


            return this;

        }

        /// <summary>
        /// Gets the services.
        /// </summary>
        /// <value>
        /// The services.
        /// </value>
        public IServiceCollection Services { get; }
    }

}
