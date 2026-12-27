#pragma warning disable EF1001 // The provider has the setting, but offers it to its own tests only.
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Query.Internal;
using System;
using System.Linq.Expressions;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>Writes the SQL that sorts and converts as SQL Server does.</summary>
    internal sealed class PostgreSqlQuerySqlGeneratorFactory(
        QuerySqlGeneratorDependencies dependencies,
        IRelationalTypeMappingSource typeMappingSource,
        INpgsqlSingletonOptions options) : IQuerySqlGeneratorFactory
    {
        public QuerySqlGenerator Create() => new Generator(dependencies, typeMappingSource, options.PostgresVersion);

        /// <summary>
        /// Records without a value come first, where PostgreSQL would sort them last. A number that becomes a whole
        /// number is cut, where PostgreSQL would round it.
        /// </summary>
        private sealed class Generator(QuerySqlGeneratorDependencies dependencies, IRelationalTypeMappingSource typeMappingSource, Version version)
            : NpgsqlQuerySqlGenerator(dependencies, typeMappingSource, reverseNullOrderingEnabled: true, version)
        {
            protected override Expression VisitSqlUnary(SqlUnaryExpression unary) =>
                base.VisitSqlUnary(IsCut(unary) ? unary.Update(Truncate(unary.Operand)) : unary);

            private static bool IsCut(SqlUnaryExpression unary) =>
                unary.OperatorType == ExpressionType.Convert &&
                (unary.Type == typeof(int) || unary.Type == typeof(long)) &&
                (unary.Operand.Type == typeof(decimal) || unary.Operand.Type == typeof(double));

            private static SqlExpression Truncate(SqlExpression number) =>
                new SqlFunctionExpression("trunc", [number], nullable: true, argumentsPropagateNullability: [true], number.Type, number.TypeMapping);
        }
    }
}
