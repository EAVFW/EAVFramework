using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>Translates text searches, <c>round</c> of a number, seconds, and the fraction of a second.</summary>
    internal sealed class PostgreSqlTranslator(ISqlExpressionFactory sql, bool caseInsensitive)
        : PortableTranslator(sql), IMemberTranslatorPlugin, IMemberTranslator
    {
        // Knows the letters of all alphabets, and is the same in every database.
        private const string FastCollation = "pg_c_utf8";

        private static readonly MethodInfo Round = typeof(Math).GetMethod(nameof(Math.Round), [typeof(double)])!;
        private static readonly MemberInfo Millisecond = typeof(DateTime).GetProperty(nameof(DateTime.Millisecond))!;

        IEnumerable<IMemberTranslator> IMemberTranslatorPlugin.Translators => [this];

        public override SqlExpression? Translate(SqlExpression? instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger) =>
            method == Round ? RoundAwayFromZero(arguments[0]) : base.Translate(instance, method, arguments, logger);

        /// <summary>The seconds of a moment are part of its milliseconds in PostgreSQL.</summary>
        public SqlExpression? Translate(SqlExpression? instance, MemberInfo member, Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger) =>
            member == Millisecond
                ? Sql.Modulo(
                    Sql.Convert(Function("date_part", typeof(double), Sql.Constant("milliseconds"), instance!), typeof(int)),
                    Sql.Constant(1000))
                : null;

        /// <summary>
        /// A search with a collation that ignores case compares character by character, and takes minutes in a long text.
        /// </summary>
        protected override SqlExpression? Position(SqlExpression text, SqlExpression part) =>
            caseInsensitive ? Function("strpos", typeof(int), Lower(text), Lower(part)) : null;

        protected override SqlExpression SecondsBetween(SqlExpression start, SqlExpression end) =>
            Sql.Convert(Sql.Subtract(Seconds(end), Seconds(start)), typeof(decimal));

        private SqlExpression Lower(SqlExpression text) =>
            Function("lower", typeof(string), new CollateExpression(Sql.ApplyDefaultTypeMapping(text)!, FastCollation));

        /// <summary>PostgreSQL rounds the half of a number to the even side, and that of a decimal away from zero.</summary>
        private SqlExpression RoundAwayFromZero(SqlExpression number) =>
            Sql.Convert(Function("round", typeof(decimal), Sql.Convert(number, typeof(decimal))), typeof(double));

        /// <summary>The whole seconds since 1970: <c>date_part('epoch', date_trunc('second', moment))</c>.</summary>
        private SqlExpression Seconds(SqlExpression moment) =>
            Function("date_part", typeof(double), Sql.Constant("epoch"),
                Function("date_trunc", typeof(DateTime), Sql.Constant("second"), moment));
    }
}
