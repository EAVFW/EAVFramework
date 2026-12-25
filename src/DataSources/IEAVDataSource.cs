#nullable enable

using Microsoft.EntityFrameworkCore;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// A database product the framework can keep its data in. This is the only place where the framework
    /// asks which database it talks to; everything else is left to the EF Core provider.
    /// </summary>
    /// <remarks>
    /// EF Core keeps one internal service provider and one model per distinct configuration, so two instances
    /// that are configured alike must be equal, and must return the same hash code.
    /// </remarks>
    public interface IEAVDataSource
    {
        /// <summary>The short name an app uses to choose the source, like <c>SqlServer</c>.</summary>
        string Name { get; }

        /// <summary>The name of the EF Core provider, as in <c>context.Database.ProviderName</c>.</summary>
        string ProviderName { get; }

        /// <summary>Migrations and scripts.</summary>
        DataSourceSchema Schema { get; }

        /// <summary>The model, saving and querying.</summary>
        DataSourceRuntime Runtime { get; }

        /// <summary>
        /// Points a context at a database: the EF Core provider, the migrations history table and this source.
        /// </summary>
        /// <param name="connectionString">The database, or null when the context only generates scripts.</param>
        /// <param name="schema">The database schema of the migrations history table.</param>
        void Configure(DbContextOptionsBuilder options, string? connectionString, string schema);
    }
}
