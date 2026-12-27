#nullable enable

using Microsoft.OData.Edm;
using System;
using System.Linq.Expressions;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// The arguments of the functions in OData filters. A filter mixes the DateTime of a column with the
    /// DateTimeOffset or Date of a constant.
    /// </summary>
    internal static class FilterArgument
    {
        /// <summary>The argument as a DateTime in UTC, which is how moments are stored.</summary>
        public static Expression AsUtc(Expression argument)
        {
            if (FindCastOfColumn(argument) is { } column)
                return column;

            if (argument is MemberExpression { Expression: null, Member.Name: nameof(DateTimeOffset.UtcNow) })
                return Expression.Property(null, typeof(DateTime), nameof(DateTime.UtcNow));

            if (argument.Type == typeof(DateTimeOffset))
                return Expression.Property(argument, nameof(DateTimeOffset.UtcDateTime));

            if (argument.Type == typeof(Date))
                return Expression.Call(typeof(DateTime), nameof(DateTime.SpecifyKind), null,
                    Expression.Convert(argument, typeof(DateTime)), Expression.Constant(DateTimeKind.Utc));

            return argument;
        }

        /// <summary>
        /// The column in <c>cast(column,Edm.DateTimeOffset)</c>, or null. The cast adds nothing, because the column is in UTC.
        /// </summary>
        private static Expression? FindCastOfColumn(Expression argument)
        {
            if (argument is MemberExpression { Member.Name: nameof(Nullable<DateTimeOffset>.Value), Expression: { } nullable })
                argument = nullable;

            if (argument is not UnaryExpression { NodeType: ExpressionType.Convert, Operand: var operand })
                return null;

            if (operand.Type == typeof(DateTime?))
                return Expression.Property(operand, nameof(Nullable<DateTime>.Value));

            return operand.Type == typeof(DateTime) ? operand : null;
        }
    }
}
