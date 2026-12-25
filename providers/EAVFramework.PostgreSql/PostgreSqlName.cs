using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// PostgreSQL cuts a name after 63 bytes, so two long names can become the same one, and the app would look for the
    /// whole name.
    /// </summary>
    internal static class PostgreSqlName
    {
        private const int MaxBytes = 63;
        private const int HashLength = 8;

        /// <summary>Shortens the name of a key or an index, which only the migrations use. It ends with a part of its hash.</summary>
        public static string Limit(string name)
        {
            if (Fits(name))
                return name;

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..HashLength];
            return $"{Start(name, MaxBytes - HashLength - 1)}_{hash}";
        }

        /// <summary>Refuses the names of schemas, tables and columns that are too long, because the app queries them.</summary>
        public static void Check(IEnumerable<MigrationOperation> operations)
        {
            foreach (var operation in operations)
            {
                switch (operation)
                {
                    case CreateTableOperation table:
                        Check("schema", table.Schema, table.Name);
                        Check("table", table.Name, table.Name);
                        table.Columns.ForEach(column => Check("column", column.Name, table.Name));
                        break;
                    case AddColumnOperation column:
                        Check("column", column.Name, column.Table);
                        break;
                }
            }
        }

        private static void Check(string kind, string? name, string table)
        {
            if (name != null && !Fits(name))
                throw new NotSupportedException(
                    $"The name of the {kind} '{name}' for the entity with the table '{table}' is longer than {MaxBytes} bytes, " +
                    "which is all PostgreSQL has room for. Give it a shorter name in the manifest.");
        }

        private static bool Fits(string name) => Encoding.UTF8.GetByteCount(name) <= MaxBytes;

        /// <summary>As many whole characters as there is room for.</summary>
        private static string Start(string name, int maxBytes)
        {
            var start = new StringBuilder();
            foreach (var character in name.EnumerateRunes())
            {
                maxBytes -= character.Utf8SequenceLength;
                if (maxBytes < 0)
                    break;
                start.Append(character);
            }

            return start.ToString();
        }
    }
}
