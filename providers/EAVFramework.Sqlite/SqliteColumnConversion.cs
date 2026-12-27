using EAVFramework.DataSources.Portable;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// Gives the values of a column the form that EF Core writes for its new type. SQLite itself keeps any value in any
    /// column, and a filter then misses it. A value that does not fit stops the migration.
    /// </summary>
    internal static class SqliteColumnConversion
    {
        private const string HexadecimalId =
            "{0} GLOB '????????-????-????-????-????????????' AND replace({0}, '-', '') NOT GLOB '*[^0-9A-F]*'";

        private static readonly Dictionary<(Type From, Type To), Func<string, AlterColumnOperation, string>> Expressions = new()
        {
            [(typeof(int), typeof(decimal))] = (value, _) => $"{value} || '.0'",
            [(typeof(int), typeof(double))] = (value, _) => value,
            [(typeof(int), typeof(string))] = (value, _) => value,
            [(typeof(int), typeof(bool))] = (value, _) => $"{value} <> 0",
            [(typeof(decimal), typeof(int))] = (value, _) => $"CAST({value} AS INTEGER)",
            [(typeof(decimal), typeof(double))] = (value, _) => value,
            [(typeof(decimal), typeof(string))] = (value, column) => WithAllDecimals(value, column.OldColumn.Scale ?? 0),
            [(typeof(double), typeof(int))] = (value, _) => $"CAST({value} AS INTEGER)",
            [(typeof(double), typeof(decimal))] = (value, column) => RoundToDecimal(value, column.Scale ?? 0),
            [(typeof(bool), typeof(int))] = (value, _) => value,
            [(typeof(bool), typeof(string))] = (value, _) => value,
            [(typeof(Guid), typeof(string))] = (value, _) => value,
            [(typeof(string), typeof(Guid))] = (value, _) => $"upper({value})"
        };

        /// <summary>The statements that convert the values from one type to another, or null when there is none.</summary>
        public static string[]? Create(AlterColumnOperation column, Type from, Type to) =>
            Expressions.TryGetValue((from, to), out var expression) ? Rewrite(column, to, value => expression(value, column)) : null;

        /// <summary>The statements that look whether all texts fit in a shorter column.</summary>
        public static string[] CheckLength(AlterColumnOperation column) => Rewrite(column, typeof(string), value => value);

        /// <summary>
        /// The new values get a column of their own; the old column disappears when EF Core creates the table again to
        /// alter the new one, and so does the check. Each statement is a command of its own, because the driver does not
        /// report an error in a later statement of a command.
        /// </summary>
        private static string[] Rewrite(AlterColumnOperation column, Type type, Func<string, string> convert)
        {
            var table = PortableSchema.Quote(column.Table);
            var name = PortableSchema.Quote(column.Name);
            var oldName = PortableSchema.Quote($"ef_old_{column.Name}");
            var check = PortableSchema.Quote($"a value of {column.Table}.{column.Name} does not fit in its new type");

            return
            [
                $"ALTER TABLE {table} RENAME COLUMN {name} TO {oldName};",
                $"ALTER TABLE {table} ADD {name} {StoreType(type)} NULL CONSTRAINT {check} CHECK ({Fits(name, column, type)});",
                $"UPDATE {table} SET {name} = {convert(oldName)} WHERE {oldName} IS NOT NULL;"
            ];
        }

        private static string StoreType(Type type) =>
            type == typeof(int) || type == typeof(bool) ? "INTEGER" : type == typeof(double) ? "REAL" : "TEXT";

        private static string Fits(string name, AlterColumnOperation column, Type type)
        {
            if (type == typeof(int))
                return $"{name} BETWEEN {int.MinValue} AND {int.MaxValue}";
            if (type == typeof(Guid))
                return string.Format(HexadecimalId, name);
            if (type == typeof(string) && column.MaxLength is int length)
                return $"length({name}) <= {length}";
            if (type == typeof(decimal) && column.Precision is int precision)
                return $"abs(CAST({name} AS REAL)) < 1e{precision - (column.Scale ?? 0)}";
            return "1";
        }

        /// <summary>EF Core writes a decimal with at least one decimal and without further zeros: 5.0 and 2.25.</summary>
        private static string RoundToDecimal(string value, int scale)
        {
            // Adding zero turns -0.0 into 0.0.
            var rounded = $"printf('%.{Math.Max(scale, 1)}f', round({value}, {scale}) + 0.0)";
            return $"rtrim(replace(rtrim({rounded}, '0') || ' ', '. ', '.0'))";
        }

        /// <summary>A text shows all decimals of the old column: 5.0000 and 2.2500.</summary>
        private static string WithAllDecimals(string value, int scale) => scale == 0
            ? $"substr({value}, 1, instr({value}, '.') - 1)"
            : $"substr({value} || '{string.Concat(Enumerable.Repeat('0', scale))}', 1, instr({value}, '.') + {scale})";
    }
}
