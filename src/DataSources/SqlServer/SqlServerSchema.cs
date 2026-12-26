#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.DataSources.SqlServer
{
    /// <summary>
    /// The generated migrations are written for SQL Server, so nothing is adapted. There is no target model either:
    /// the SQL Server generator would use it, and existing apps rely on the scripts it writes without one.
    /// </summary>
    internal sealed class SqlServerSchema : DataSourceSchema
    {
        public override IEnumerable<string> SplitScript(string script) => script.Split("GO");

        public override IManifestPermissionGenerator CreatePermissionGenerator(IParameterGenerator parameters) =>
            new ManifestPermissionGenerator(parameters);

        internal static string CreateSql(BaseTableCopy copy)
        {
            var assignments = string.Join("\n", copy.Columns
                .Select(column => $"\t[{copy.Schema}].[{copy.Table}].[{column}] = BaseRecords.[{column}],"));

            return $"""
                UPDATE
                [{copy.Schema}].[{copy.Table}]
                SET
                {assignments.Trim(',')}
                FROM
                    [{copy.Schema}].[{copy.Table}] Records
                INNER JOIN
                    [{copy.Schema}].[{copy.BaseTable}] BaseRecords
                ON 
                    records.Id = BaseRecords.Id;
                """;
        }
    }
}
