#nullable enable

using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>The tables of a database after a number of migration operations.</summary>
    internal sealed class MigratedTables
    {
        private readonly Dictionary<(string? Schema, string Name), MigratedTable> _tables = new();

        public IEnumerable<MigratedTable> All => _tables.Values;

        public static MigratedTables After(IEnumerable<MigrationOperation> operations)
        {
            var tables = new MigratedTables();
            foreach (var operation in operations)
                tables.Apply(operation);
            return tables;
        }

        public MigratedTable Find(string? schema, string name) =>
            _tables.TryGetValue((schema, name), out var table)
                ? table
                : throw new InvalidOperationException($"No earlier migration creates the table '{name}'.");

        /// <summary>What has a name in the schema, or null. Tables and indexes share their names there.</summary>
        public string? FindOwner(string? schema, string name, StringComparison comparison)
        {
            foreach (var (key, table) in _tables)
            {
                if (key.Schema != schema)
                    continue;
                if (name.Equals(table.Name, comparison))
                    return "a table";
                if (table.Indexes.Keys.Any(index => name.Equals(index, comparison)))
                    return $"an index of '{table.Name}'";
            }

            return null;
        }

        /// <summary>Follows the operations the framework generates; others would make the picture wrong.</summary>
        public void Apply(MigrationOperation operation)
        {
            switch (operation)
            {
                case CreateTableOperation table:
                    _tables[(table.Schema, table.Name)] = new MigratedTable(table);
                    break;
                case DropTableOperation table:
                    _tables.Remove((table.Schema, table.Name));
                    break;
                case AlterColumnOperation column:
                    Find(column.Schema, column.Table).Columns[column.Name] = column;
                    break;
                case AddColumnOperation column:
                    Find(column.Schema, column.Table).Columns[column.Name] = column;
                    break;
                case AddForeignKeyOperation key:
                    Find(key.Schema, key.Table).ForeignKeys[key.Name] = key;
                    break;
                case DropForeignKeyOperation key:
                    Find(key.Schema, key.Table).ForeignKeys.Remove(key.Name);
                    break;
                case CreateIndexOperation index:
                    Find(index.Schema, index.Table).Indexes[index.Name] = index;
                    break;
                case DropIndexOperation index:
                    Find(index.Schema, index.Table!).Indexes.Remove(index.Name);
                    break;
                case SqlOperation or EnsureSchemaOperation:
                    break;
                default:
                    throw new NotSupportedException(
                        $"A migration has the operation {operation.GetType().Name}, which only SQL Server supports.");
            }
        }
    }

    /// <summary>A table of a database, described by the operations that made it what it is.</summary>
    internal sealed class MigratedTable
    {
        public MigratedTable(CreateTableOperation table)
        {
            Name = table.Name;
            PrimaryKey = table.PrimaryKey;

            foreach (var column in table.Columns)
                Columns.Add(column.Name, column);
            foreach (var key in table.ForeignKeys)
                ForeignKeys.Add(key.Name, key);
        }

        public string Name { get; }

        public AddPrimaryKeyOperation? PrimaryKey { get; }

        public Dictionary<string, ColumnOperation> Columns { get; } = new();

        public Dictionary<string, AddForeignKeyOperation> ForeignKeys { get; } = new();

        public Dictionary<string, CreateIndexOperation> Indexes { get; } = new();
    }
}
