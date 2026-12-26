#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// What the sources other than SQL Server have in common: the generated migrations are rewritten so that the
    /// migrations generator of the EF Core provider chooses the column types and the SQL.
    /// </summary>
    /// <param name="collation">
    /// The collation that makes text columns ignore upper and lower case, as SQL Server does, or null to leave it out.
    /// </param>
    public abstract class PortableSchema(string? collation) : DataSourceSchema
    {
        private const string IndexPrefix = "IX_";

        // The clients read a row version as 8 bytes, so a row that has not been saved by an app has 8 zero bytes.
        private const int RowVersionLength = 8;

        protected string? Collation => collation;

        /// <summary>The name of a table in hand-written SQL.</summary>
        protected internal abstract string QuoteTable(string? schema, string table);

        /// <summary>A value in hand-written SQL as the id of a row.</summary>
        protected internal abstract string ToId(string expression);

        /// <summary>A new id in hand-written SQL.</summary>
        protected internal abstract string NewId { get; }

        /// <summary>A name in hand-written SQL.</summary>
        public static string Quote(string name) => $"\"{name.Replace("\"", "\"\"")}\"";

        /// <summary>
        /// The statements that convert the values of a column before it gets a new type, with the result SQL Server has, or
        /// null when this source cannot do that. The attribute is then refused.
        /// </summary>
        protected abstract string[]? ConvertValues(AlterColumnOperation column, Type from, Type to);

        /// <summary>Shortens the name of a key or an index to what the source accepts.</summary>
        protected virtual string LimitName(string name) => name;

        /// <summary>How the source compares the names of tables and indexes.</summary>
        protected virtual StringComparison NameComparison => StringComparison.Ordinal;

        public override void AdaptOperations(List<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier)
        {
            var tables = MigratedTables.After(earlier);

            foreach (var operation in operations.ToArray())
            {
                Adapt(operation, tables);
                tables.Apply(operation);

                if (operation is AlterColumnOperation column)
                    InsertBefore(operations, column, ConvertValues(column));
            }
        }

        public override IManifestPermissionGenerator CreatePermissionGenerator(IParameterGenerator parameters) =>
            new PortablePermissionGenerator(this, parameters);

        /// <summary>Changes a column from what SQL Server needs to what this source needs.</summary>
        protected virtual void AdaptColumn(ColumnOperation column)
        {
            SqlServerColumnType.Translate(column);

            if (column.IsRowVersion)
            {
                column.IsRowVersion = false;
                column.IsNullable = false;
                column.DefaultValue = new byte[RowVersionLength];
            }

            if (column.ClrType == typeof(string))
                column.Collation = collation;
        }

        /// <summary>Describes the tables the operations lead to in a model.</summary>
        protected static void DescribeTables(ModelBuilder modelBuilder, IEnumerable<MigrationOperation> operations) =>
            TargetModel.Describe(modelBuilder, MigratedTables.After(operations));

        private void Adapt(MigrationOperation operation, MigratedTables tables)
        {
            switch (operation)
            {
                case CreateTableOperation table:
                    if (tables.FindOwner(table.Schema, table.Name, NameComparison) is { } tableOwner)
                        throw new NotSupportedException(
                            $"The table '{table.Name}' cannot be created, because {tableOwner} has that name already. " +
                            "Give the entity another plural name in the manifest.");
                    table.Columns.ForEach(AdaptColumn);
                    table.ForeignKeys.ForEach(key => key.Name = LimitName(key.Name));
                    if (table.PrimaryKey is { } primaryKey)
                        primaryKey.Name = LimitName(primaryKey.Name);
                    break;
                case AlterColumnOperation column:
                    AdaptColumn(column);
                    column.OldColumn = tables.Find(column.Schema, column.Table).Columns[column.Name];
                    break;
                case AddColumnOperation column:
                    AdaptColumn(column);
                    break;
                case AddForeignKeyOperation key:
                    key.Name = LimitName(key.Name);
                    break;
                case DropForeignKeyOperation key:
                    key.Name = LimitName(key.Name);
                    break;
                case CreateIndexOperation index:
                    var indexName = IndexName(index.Table, index.Name);
                    if (tables.FindOwner(index.Schema, indexName, NameComparison) is { } indexOwner)
                        throw new NotSupportedException(
                            $"The index '{index.Name}' of '{index.Table}' becomes '{indexName}', but {indexOwner} has that name already. " +
                            "Give the key another name in the manifest.");
                    index.Name = indexName;
                    break;
                case DropIndexOperation index:
                    index.Name = IndexName(index.Table!, index.Name);
                    break;
                case SqlOperation sql when BaseTableCopy.Find(sql) is { } copy:
                    sql.Sql = CreateSql(copy);
                    break;
            }
        }

        protected static void InsertBefore(List<MigrationOperation> operations, MigrationOperation operation, string[] statements) =>
            operations.InsertRange(operations.IndexOf(operation), statements.Select(sql => new SqlOperation { Sql = sql }));

        private string[] ConvertValues(AlterColumnOperation column)
        {
            var from = Nullable.GetUnderlyingType(column.OldColumn.ClrType) ?? column.OldColumn.ClrType;
            var to = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
            if (from == to)
                return [];

            return ConvertValues(column, from, to) ?? throw new NotSupportedException(
                $"The attribute '{column.Name}' of '{column.Table}' goes from {from.Name} to {to.Name}, and this data source " +
                "does not convert its values. Add an attribute with the new type instead.");
        }

        /// <summary>
        /// SQL Server lets two tables have an index with the same name, and the name of a key in a manifest is often
        /// used in more than one entity. Elsewhere the name of the table must be part of it.
        /// </summary>
        private string IndexName(string table, string name)
        {
            var prefix = $"{IndexPrefix}{table}_";
            if (name.StartsWith(prefix, StringComparison.Ordinal))
                return LimitName(name);

            var ownName = name.StartsWith(IndexPrefix, StringComparison.Ordinal) ? name[IndexPrefix.Length..] : name;
            return LimitName(prefix + ownName);
        }

        private string CreateSql(BaseTableCopy copy)
        {
            var table = QuoteTable(copy.Schema, copy.Table);
            var baseTable = QuoteTable(copy.Schema, copy.BaseTable);
            var id = Quote("Id");
            var assignments = copy.Columns.Select(Quote)
                .Select(column => $"    {column} = (SELECT b.{column} FROM {baseTable} b WHERE b.{id} = {table}.{id})");

            return $"UPDATE {table} SET\n{string.Join(",\n", assignments)};";
        }
    }
}
