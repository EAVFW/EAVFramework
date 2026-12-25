using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>SQLite has no schemas, so the name of a table must be enough to find it.</summary>
    internal static class SqliteTableNames
    {
        public static void RemoveSchemas(IReadOnlyCollection<MigrationOperation> operations, IEnumerable<MigrationOperation> earlier)
        {
            var names = new HashSet<string>(earlier.OfType<CreateTableOperation>().Select(table => table.Name), StringComparer.OrdinalIgnoreCase);

            foreach (var table in operations.OfType<CreateTableOperation>())
            {
                if (!names.Add(table.Name))
                    throw new NotSupportedException(
                        $"The table '{table.Name}' in the schema '{table.Schema}' cannot be created, because another entity has a table " +
                        "with that name. SQLite has no schemas: give one of the entities another plural name.");
            }

            foreach (var operation in operations)
                RemoveSchema(operation);
        }

        private static void RemoveSchema(MigrationOperation operation)
        {
            switch (operation)
            {
                case CreateTableOperation table:
                    table.Schema = null;
                    table.Columns.ForEach(RemoveSchema);
                    table.ForeignKeys.ForEach(RemoveSchema);
                    if (table.PrimaryKey is { } primaryKey)
                        primaryKey.Schema = null;
                    break;
                case DropTableOperation table:
                    table.Schema = null;
                    break;
                case ColumnOperation column:
                    column.Schema = null;
                    break;
                case AddForeignKeyOperation key:
                    key.Schema = null;
                    key.PrincipalSchema = null;
                    break;
                case DropForeignKeyOperation key:
                    key.Schema = null;
                    break;
                case CreateIndexOperation index:
                    index.Schema = null;
                    break;
                case DropIndexOperation index:
                    index.Schema = null;
                    break;
            }
        }
    }
}
