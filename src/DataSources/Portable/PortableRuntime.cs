#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// What the sources beside SQL Server have in common: they get from the framework what SQL Server does itself.
    /// </summary>
    public abstract class PortableRuntime : DataSourceRuntime
    {
        /// <summary>The method <see cref="SecondsBetween"/>, which each source translates to its own SQL.</summary>
        public static MethodInfo SecondsBetweenMethod { get; } =
            typeof(PortableRuntime).GetMethod(nameof(SecondsBetween), BindingFlags.Static | BindingFlags.Public)!;

        public override IReadOnlyDictionary<string, Func<IReadOnlyList<Expression>, Expression>> FilterFunctions { get; } =
            new Dictionary<string, Func<IReadOnlyList<Expression>, Expression>>
            {
                ["datediffsecond"] = arguments => Expression.Call(SecondsBetweenMethod,
                    FilterArgument.AsUtc(arguments[0]), FilterArgument.AsUtc(arguments[1]))
            };

        /// <summary>
        /// The number of times the clock passes a whole second between two moments, as DATEDIFF counts in SQL Server.
        /// Only for queries. A decimal, because that is what the function returns in OData.
        /// </summary>
        public static decimal SecondsBetween(DateTime start, DateTime end) =>
            throw new InvalidOperationException($"{nameof(SecondsBetween)} runs in the database only.");

        public override void AdaptModel(ModelBuilder modelBuilder, IReadOnlyDictionary<string, EntityDefinition> entities)
        {
            ColumnLimits.Describe(modelBuilder, entities);

            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetDeclaredProperties()))
                AdaptProperty(property);
        }

        public override void BeforeSave(DbContext context)
        {
            foreach (var entry in context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
            {
                ColumnLimits.Enforce(entry);
                RowVersion.Renew(entry);
            }
        }

        protected virtual void AdaptProperty(IMutableProperty property)
        {
            if (RowVersion.IsRowVersion(property))
                RowVersion.LeaveToTheFramework(property);
        }
    }
}
