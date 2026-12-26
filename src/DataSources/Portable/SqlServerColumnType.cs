#nullable enable

using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// The generated migrations, and <c>sql.type</c> in a manifest, name column types of SQL Server. Only their length
    /// and precision are kept: the EF Core provider chooses the type that fits the .NET type of the column.
    /// </summary>
    internal static class SqlServerColumnType
    {
        private static readonly Regex Pattern = new(@"^\s*(?<name>[a-z0-9 ]+?)\s*(\((?<arguments>[^)]*)\))?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, Action<ColumnOperation, int?[]>> KnownTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["nvarchar"] = SetLength,
            ["varchar"] = SetLength,
            ["nchar"] = SetLength,
            ["char"] = SetLength,
            ["varbinary"] = SetLength,
            ["binary"] = SetLength,
            ["ntext"] = Ignore,
            ["text"] = Ignore,
            ["decimal"] = SetPrecision,
            ["numeric"] = SetPrecision,
            ["money"] = (column, _) => SetPrecision(column, new int?[] { 19, 4 }),
            ["smallmoney"] = (column, _) => SetPrecision(column, new int?[] { 10, 4 }),
            ["datetime2"] = SetPrecision,
            ["time"] = SetPrecision,
            ["datetime"] = Ignore,
            ["smalldatetime"] = Ignore,
            ["date"] = Ignore,
            ["float"] = Ignore,
            ["real"] = Ignore,
            ["bigint"] = Ignore,
            ["int"] = Ignore,
            ["smallint"] = Ignore,
            ["tinyint"] = Ignore,
            ["bit"] = Ignore,
            ["uniqueidentifier"] = Ignore
        };

        public static void Translate(ColumnOperation column)
        {
            var clrType = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
            if (clrType.Namespace?.StartsWith("NetTopologySuite", StringComparison.Ordinal) == true)
                throw Refuse(column, "is a point");

            if (column.ColumnType == null)
                return;

            var match = Pattern.Match(column.ColumnType);
            if (!match.Success || !KnownTypes.TryGetValue(match.Groups["name"].Value, out var translate))
                throw Refuse(column, $"has the SQL Server type '{column.ColumnType}'");

            translate(column, ReadArguments(match.Groups["arguments"].Value));
            column.ColumnType = null;
        }

        // "max" is no length at all.
        private static int?[] ReadArguments(string arguments) => arguments
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(argument => int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : (int?)null)
            .ToArray();

        private static void SetLength(ColumnOperation column, int?[] arguments) =>
            column.MaxLength = arguments.FirstOrDefault();

        private static void SetPrecision(ColumnOperation column, int?[] arguments)
        {
            column.Precision = arguments.FirstOrDefault() ?? column.Precision;
            column.Scale = arguments.ElementAtOrDefault(1) ?? column.Scale;
        }

        private static void Ignore(ColumnOperation column, int?[] arguments)
        {
        }

        private static NotSupportedException Refuse(ColumnOperation column, string reason) => new(
            $"The attribute '{column.Name}' of '{column.Table}' {reason}, which this data source does not support.");
    }
}
