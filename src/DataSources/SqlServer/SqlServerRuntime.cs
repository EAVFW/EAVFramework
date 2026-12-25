#nullable enable

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;

namespace EAVFramework.DataSources.SqlServer
{
    internal sealed class SqlServerRuntime : DataSourceRuntime
    {
        private static readonly MethodInfo DateDiffSecond = FindDateDiffSecond(typeof(DateTime));
        private static readonly MethodInfo DateDiffSecondWithOffset = FindDateDiffSecond(typeof(DateTimeOffset));

        public override IReadOnlyDictionary<string, Func<IReadOnlyList<Expression>, Expression>> FilterFunctions { get; } =
            new Dictionary<string, Func<IReadOnlyList<Expression>, Expression>>
            {
                ["datediffsecond"] = arguments => SecondsBetween(arguments[0], arguments[1])
            };

        protected override SaveFailure ClassifyDatabaseError(DbException exception) => (exception as SqlException)?.Number switch
        {
            2601 or 2627 => SaveFailure.DuplicateKey, // a unique index, a key
            547 => SaveFailure.ForeignKey,
            1205 or 3960 => SaveFailure.Conflict, // chosen as the victim of a deadlock, a snapshot that is too old
            _ => SaveFailure.Other
        };

        private static Expression SecondsBetween(Expression start, Expression end)
        {
            var functions = Expression.Constant(EF.Functions);

            return start.Type == typeof(DateTimeOffset) && end.Type == typeof(DateTimeOffset)
                ? Expression.Call(DateDiffSecondWithOffset, functions, start, end)
                : Expression.Call(DateDiffSecond, functions, FilterArgument.AsUtc(start), FilterArgument.AsUtc(end));
        }

        private static MethodInfo FindDateDiffSecond(Type moment) => typeof(SqlServerDbFunctionsExtensions).GetMethod(
            nameof(SqlServerDbFunctionsExtensions.DateDiffSecond), new[] { typeof(DbFunctions), moment, moment })!;
    }
}
