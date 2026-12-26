using System;
using System.Collections.Generic;

namespace EAVFramework.DataSources.PostgreSql
{
    /// <summary>
    /// How the values of a column get another type. PostgreSQL rounds where SQL Server cuts, writes some texts in another
    /// way, and leaves some types to whoever writes the SQL.
    /// </summary>
    internal static class PostgreSqlColumnConversion
    {
        private static readonly HashSet<(Type From, Type To)> DoneByTheProvider =
        [
            (typeof(int), typeof(decimal)),
            (typeof(int), typeof(double)),
            (typeof(int), typeof(string)),
            (typeof(decimal), typeof(double)),
            (typeof(decimal), typeof(string))
        ];

        // The 64 bits of a number without its sign, which are its exponent and its whole part.
        private const string Bits = "('x' || encode(float8send(abs({0})), 'hex'))::bit(64)::bigint";
        private const string WholePart = $"(({Bits} & 4503599627370495) + 4503599627370496)::numeric";
        private const string Exponent = $"({Bits} >> 52) - 1075";

        /// <summary>
        /// The value of a number with all its decimals: 0.00015 is a little less than that, and becomes 0.0001. A cast
        /// rounds to 15 digits first. A division has as many decimals as its first part, and 120 are more than any
        /// column needs. The sign of NaN is NaN, which stops the upgrade.
        /// </summary>
        private const string AllDecimals =
            $"sign({{0}}::numeric)::integer * round({WholePart}, 120) * 2::numeric ^ greatest({Exponent}, 0) / 2::numeric ^ greatest(-({Exponent}), 0)";

        private static readonly Dictionary<(Type From, Type To), (string Type, string Value)> Conversions = new()
        {
            [(typeof(int), typeof(bool))] = ("boolean", "{0}::boolean"),
            [(typeof(decimal), typeof(int))] = ("integer", "trunc({0})::integer"),
            [(typeof(double), typeof(int))] = ("integer", "trunc({0})::integer"),
            [(typeof(double), typeof(decimal))] = ("numeric", AllDecimals),
            [(typeof(bool), typeof(int))] = ("integer", "{0}::integer"),
            [(typeof(bool), typeof(string))] = ("text", "{0}::integer::text"),
            [(typeof(Guid), typeof(string))] = ("text", "upper({0}::text)"),
            [(typeof(string), typeof(Guid))] = ("uuid", "{0}::uuid")
        };

        /// <summary>
        /// The statements that convert the values, given the quoted names, or null when there are none. The provider then
        /// gives the column its length, precision and collation.
        /// </summary>
        /// <param name="precision">The precision of a decimal. Without one there is no scale to round to.</param>
        public static string[]? Create(string table, string column, Type from, Type to, int? precision)
        {
            if (DoneByTheProvider.Contains((from, to)) || (to == typeof(decimal) && precision == null))
                return [];

            return Conversions.TryGetValue((from, to), out var conversion)
                ? [$"ALTER TABLE {table} ALTER COLUMN {column} TYPE {conversion.Type} USING {string.Format(conversion.Value, column)};"]
                : null;
        }
    }
}
