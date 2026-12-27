#nullable enable

using EAVFramework.DataSources.SqlServer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System.Collections.Generic;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// Values to be copied from the table of a base entity to the table of a derived entity with the same Id,
    /// when the entity goes from one table per type to one table per concrete type.
    /// </summary>
    public sealed record BaseTableCopy(string Schema, string Table, string BaseTable, IReadOnlyList<string> Columns)
    {
        private const string Annotation = "EAVFramework:BaseTableCopy";

        /// <summary>
        /// Adds the copy to a migration as SQL for SQL Server. Other sources find it with <see cref="Find"/>
        /// and replace the SQL. Called by the generated migrations.
        /// </summary>
        public static void Add(MigrationBuilder migrationBuilder, string schema, string table, string baseTable, string[] columns)
        {
            var copy = new BaseTableCopy(schema, table, baseTable, columns);
            migrationBuilder.Sql(SqlServerSchema.CreateSql(copy)).Annotation(Annotation, copy);
        }

        /// <summary>The copy an operation stands for, or null when the operation is something else.</summary>
        public static BaseTableCopy? Find(MigrationOperation operation) =>
            operation.FindAnnotation(Annotation)?.Value as BaseTableCopy;
    }
}
