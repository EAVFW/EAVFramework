#pragma warning disable EF1001 // The provider translates Contains here, before it asks a translator.
using Microsoft.EntityFrameworkCore.Query;
using Npgsql.EntityFrameworkCore.PostgreSQL.Query.Internal;
using System.Linq.Expressions;
using System.Reflection;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// Sends <c>Contains</c> to <see cref="PostgreSqlTranslator"/>, as <c>IndexOf(…) >= 0</c>. The provider would use LIKE, which
    /// is slow in a column that ignores case.
    /// </summary>
    internal sealed class PostgreSqlSqlTranslatingExpressionVisitorFactory(RelationalSqlTranslatingExpressionVisitorDependencies dependencies)
        : IRelationalSqlTranslatingExpressionVisitorFactory
    {
        public RelationalSqlTranslatingExpressionVisitor Create(QueryCompilationContext queryCompilationContext,
            QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor) =>
            new Visitor(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor);

        private sealed class Visitor(RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
            QueryCompilationContext queryCompilationContext, QueryableMethodTranslatingExpressionVisitor queryableVisitor)
            : NpgsqlSqlTranslatingExpressionVisitor(dependencies, queryCompilationContext, queryableVisitor)
        {
            private static readonly MethodInfo Contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
            private static readonly MethodInfo IndexOf = typeof(string).GetMethod(nameof(string.IndexOf), [typeof(string)])!;

            protected override Expression VisitMethodCall(MethodCallExpression call) => call.Method == Contains
                ? Visit(Expression.GreaterThanOrEqual(Expression.Call(call.Object, IndexOf, call.Arguments), Expression.Constant(0)))
                : base.VisitMethodCall(call);
        }
    }
}
