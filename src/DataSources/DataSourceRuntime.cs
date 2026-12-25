#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// How a data source reads and writes records. What is not overridden is left to the EF Core provider.
    /// </summary>
    public abstract class DataSourceRuntime
    {
        /// <summary>
        /// The functions in OData filters this source translates itself, by lower case name. The delegate gets
        /// the bound arguments, with nullable values already unwrapped. All others are left to OData and EF Core.
        /// </summary>
        public virtual IReadOnlyDictionary<string, Func<IReadOnlyList<Expression>, Expression>> FilterFunctions { get; } =
            new Dictionary<string, Func<IReadOnlyList<Expression>, Expression>>();

        /// <summary>The isolation level of the transaction around a save and its plugins.</summary>
        public virtual IsolationLevel SaveIsolation => IsolationLevel.ReadUncommitted;

        /// <summary>
        /// Adds services to EF Core's own container, such as translators of LINQ methods the provider does not know.
        /// </summary>
        public virtual void ConfigureServices(IServiceCollection services)
        {
        }

        /// <summary>Changes the finished EF Core model, after all entities of the manifest are configured.</summary>
        /// <param name="entities">The entities of the manifest by collection schema name.</param>
        public virtual void AdaptModel(ModelBuilder modelBuilder, IReadOnlyDictionary<string, EntityDefinition> entities)
        {
        }

        /// <summary>Runs before every save, for values the database does not generate or check itself.</summary>
        public virtual void BeforeSave(DbContext context)
        {
        }

        /// <summary>Tells why a save failed, from the exception it threw.</summary>
        public SaveFailure Classify(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (current is DbUpdateConcurrencyException)
                    return SaveFailure.Conflict;

                if (current is DbException databaseException)
                    return ClassifyDatabaseError(databaseException);
            }

            return SaveFailure.Other;
        }

        /// <summary>Tells why the database refused a command, from the error code of its driver.</summary>
        protected virtual SaveFailure ClassifyDatabaseError(DbException exception) => SaveFailure.Other;
    }
}
