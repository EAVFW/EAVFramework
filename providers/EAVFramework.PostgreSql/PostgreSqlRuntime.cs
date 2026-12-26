using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using System.Data.Common;

namespace EAVFramework.DataSources.PostgreSql
{
    internal sealed class PostgreSqlRuntime(bool caseInsensitive) : PortableRuntime
    {
        public override void ConfigureServices(IServiceCollection services) => services
            .AddSingleton<IRelationalTypeMappingSourcePlugin, PostgreSqlMomentMapping.Plugin>()
            .AddScoped(provider => new PostgreSqlTranslator(provider.GetRequiredService<ISqlExpressionFactory>(), caseInsensitive))
            .AddScoped<IMethodCallTranslatorPlugin>(provider => provider.GetRequiredService<PostgreSqlTranslator>())
            .AddScoped<IMemberTranslatorPlugin>(provider => provider.GetRequiredService<PostgreSqlTranslator>());

        protected override SaveFailure ClassifyDatabaseError(DbException exception) => exception.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => SaveFailure.DuplicateKey,
            PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation => SaveFailure.ForeignKey,
            PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => SaveFailure.Conflict,
            _ => SaveFailure.Other
        };
    }
}
