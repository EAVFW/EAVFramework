#pragma warning disable EF1001 // The provider has no public type mapping for a moment.
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal.Mapping;
using System;
using System.Data.Common;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// Keeps the first and the last moment of .NET what they are. The driver writes exactly these two as <c>infinity</c>,
    /// which has no year.
    /// </summary>
    internal sealed class PostgreSqlMomentMapping : NpgsqlTimestampTzTypeMapping
    {
        private static readonly DateTime PostgreSqlEpoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private PostgreSqlMomentMapping() : base(typeof(DateTime))
        {
        }

        private PostgreSqlMomentMapping(RelationalTypeMappingParameters parameters) : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters) => new PostgreSqlMomentMapping(parameters);

        /// <summary>The driver takes a number for a moment too: the microseconds that PostgreSQL stores.</summary>
        protected override void ConfigureParameter(DbParameter parameter)
        {
            base.ConfigureParameter(parameter);

            if (parameter.Value is DateTime moment && IsFirstOrLast(moment))
                parameter.Value = (moment - PostgreSqlEpoch).Ticks / TimeSpan.TicksPerMicrosecond;
        }

        protected override string GenerateNonNullSqlLiteral(object value) =>
            value is DateTime moment && IsFirstOrLast(moment)
                ? $"TIMESTAMPTZ '{moment:yyyy-MM-ddTHH:mm:ss.ffffff}Z'"
                : base.GenerateNonNullSqlLiteral(value);

        private static bool IsFirstOrLast(DateTime moment) => moment == DateTime.MinValue || moment == DateTime.MaxValue;

        internal sealed class Plugin : IRelationalTypeMappingSourcePlugin
        {
            private static readonly PostgreSqlMomentMapping Mapping = new();

            public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo) =>
                mappingInfo.ClrType == typeof(DateTime) && (mappingInfo.StoreTypeName is null || mappingInfo.StoreTypeName == Mapping.StoreType)
                    ? Mapping
                    : null;
        }
    }
}
