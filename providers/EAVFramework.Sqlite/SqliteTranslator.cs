using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>Translates text searches, seconds, and the rounding of decimals.</summary>
    internal sealed class SqliteTranslator(ISqlExpressionFactory sql) : PortableTranslator(sql)
    {
        private static readonly MethodInfo Round = DecimalMethod(nameof(Math.Round));
        private static readonly MethodInfo Floor = DecimalMethod(nameof(Math.Floor));
        private static readonly MethodInfo Ceiling = DecimalMethod(nameof(Math.Ceiling));

        public override SqlExpression? Translate(SqlExpression? instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method == Round)
                return Truncate(Add(arguments[0], WhenNegative(arguments[0], -0.5m, 0.5m)));
            if (method == Floor)
                return StepFrom(arguments[0], Truncate(arguments[0]), down: true);
            if (method == Ceiling)
                return StepFrom(arguments[0], Truncate(arguments[0]), down: false);

            return base.Translate(instance, method, arguments, logger);
        }

        protected override SqlExpression Position(SqlExpression text, SqlExpression part) =>
            Function("instr", typeof(int), Lower(text), Lower(part));

        protected override SqlExpression SecondsBetween(SqlExpression start, SqlExpression end) =>
            ToDecimal(Sql.Subtract(Seconds(end), Seconds(start)));

        private SqlExpression Lower(SqlExpression text) => Function("lower", typeof(string), text);

        /// <summary>The whole seconds since 1970. The fraction is cut off first, because SQLite would round it.</summary>
        private SqlExpression Seconds(SqlExpression moment) =>
            Function("unixepoch", typeof(long),
                Function("substr", typeof(string), moment, Sql.Constant(1), Sql.Constant("yyyy-MM-dd HH:mm:ss".Length)));

        // Decimals are kept as text, and EF Core adds these functions to every connection to calculate with them exactly.

        /// <summary>A sum has the notation in which decimals are kept, which matters because equal decimals are equal texts.</summary>
        private SqlExpression ToDecimal(SqlExpression number) => Add(Sql.Convert(number, typeof(decimal)), Sql.Constant(0m));

        private SqlExpression Add(SqlExpression left, SqlExpression right) => Function("ef_add", typeof(decimal), left, right);

        private SqlExpression Compare(SqlExpression left, SqlExpression right) => Function("ef_compare", typeof(int), left, right);

        private SqlExpression Truncate(SqlExpression number) =>
            Add(number, Function("ef_negate", typeof(decimal), Function("ef_mod", typeof(decimal), number, Sql.Constant(1m))));

        private SqlExpression WhenNegative(SqlExpression number, decimal then, decimal otherwise) =>
            Sql.Case([new CaseWhenClause(Sql.LessThan(Compare(number, Sql.Constant(0m)), Sql.Constant(0)), Sql.Constant(then))],
                Sql.Constant(otherwise));

        /// <summary>The truncated number, or the whole number next to it when that was cut in the wrong direction.</summary>
        private SqlExpression StepFrom(SqlExpression number, SqlExpression truncated, bool down)
        {
            var comparison = Compare(number, truncated);
            var wrong = down ? Sql.LessThan(comparison, Sql.Constant(0)) : Sql.GreaterThan(comparison, Sql.Constant(0));

            return Add(truncated, Sql.Case([new CaseWhenClause(wrong, Sql.Constant(down ? -1m : 1m))], Sql.Constant(0m)));
        }

        private static MethodInfo DecimalMethod(string name) => typeof(Math).GetMethod(name, [typeof(decimal)])!;
    }
}
