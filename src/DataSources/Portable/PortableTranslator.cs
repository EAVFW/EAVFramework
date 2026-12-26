#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// Translates the methods in filters that the EF Core providers of these sources do not know, or that would regard
    /// upper and lower case.
    /// </summary>
    public abstract class PortableTranslator(ISqlExpressionFactory sql) : IMethodCallTranslatorPlugin, IMethodCallTranslator
    {
        private static readonly MethodInfo Contains = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;
        private static readonly MethodInfo IndexOf = typeof(string).GetMethod(nameof(string.IndexOf), new[] { typeof(string) })!;

        public IEnumerable<IMethodCallTranslator> Translators => new[] { this };

        protected ISqlExpressionFactory Sql => sql;

        public virtual SqlExpression? Translate(SqlExpression? instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method == PortableRuntime.SecondsBetweenMethod)
                return SecondsBetween(arguments[0], arguments[1]);
            if (method == Contains && Position(instance!, arguments[0]) is { } found)
                return sql.GreaterThan(found, sql.Constant(0));
            if (method == IndexOf && Position(instance!, arguments[0]) is { } position)
                return sql.Subtract(position, sql.Constant(1));

            return null;
        }

        /// <summary>
        /// Where a text is in another without regard to case, from 1, or 0 when it is not there. Wildcards are ordinary
        /// characters. Null leaves it to the provider.
        /// </summary>
        protected abstract SqlExpression? Position(SqlExpression text, SqlExpression part);

        /// <summary><see cref="PortableRuntime.SecondsBetween"/>, as a decimal.</summary>
        protected abstract SqlExpression SecondsBetween(SqlExpression start, SqlExpression end);

        /// <summary>A function that has no value when one of its arguments has none.</summary>
        protected SqlExpression Function(string name, Type type, params SqlExpression[] arguments) =>
            sql.Function(name, arguments.Select(argument => sql.ApplyDefaultTypeMapping(argument)!).ToArray(), nullable: true,
                argumentsPropagateNullability: arguments.Select(_ => true), type);
    }
}
