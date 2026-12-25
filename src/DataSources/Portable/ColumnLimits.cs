#nullable enable

using EAVFramework.Shared;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// The length of texts, the precision of decimals and the hours of a day, with the rules of SQL Server: what is too large is refused,
    /// and decimals are rounded to their scale. Databases differ in this, and some do not look at it at all.
    /// </summary>
    internal static class ColumnLimits
    {
        /// <summary>Adds the limits of the manifest to the model.</summary>
        public static void Describe(ModelBuilder modelBuilder, IReadOnlyDictionary<string, EntityDefinition> entities)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (entityType.ClrType.GetCustomAttribute<EntityAttribute>()?.CollectionSchemaName is not { } name ||
                    !entities.TryGetValue(name, out var entity))
                    continue;

                foreach (var attribute in entity.Attributes.Values.OfType<AttributeObjectDefinition>())
                {
                    if (entityType.FindProperty(attribute.SchemaName) is { } property)
                        Describe(property, attribute);
                }
            }
        }

        /// <summary>Rounds the changed decimals of a record, and refuses values that do not fit.</summary>
        public static void Enforce(EntityEntry entry)
        {
            foreach (var property in entry.Properties
                .Where(property => entry.State == EntityState.Added || property.IsModified))
            {
                if (property.CurrentValue is string text && text.Length > property.Metadata.GetMaxLength())
                    throw Refuse(property, $"is longer than {property.Metadata.GetMaxLength()} characters");

                if (property.CurrentValue is decimal number)
                    property.CurrentValue = Fit(property, number);

                if (property.CurrentValue is TimeSpan time && (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1)))
                    throw Refuse(property, "is not a time of the day");
            }
        }

        private static decimal Fit(PropertyEntry property, decimal number)
        {
            if (property.Metadata.GetPrecision() is not int precision)
                return number;

            var scale = property.Metadata.GetScale() ?? 0;
            var rounded = decimal.Round(number, Math.Min(scale, 28), MidpointRounding.AwayFromZero);

            // A decimal has at most 29 digits, so more digits than that before the point are no limit.
            if (precision - scale < 29 && Math.Abs(rounded) >= PowerOfTen(precision - scale))
                throw Refuse(property, $"does not fit in {precision} digits with {scale} decimals");

            return rounded;
        }

        private static decimal PowerOfTen(int exponent) =>
            Enumerable.Repeat(10m, exponent).Aggregate(1m, (product, ten) => product * ten);

        private static DbUpdateException Refuse(PropertyEntry property, string reason) =>
            new($"The value of {property.EntityEntry.Metadata.DisplayName()}.{property.Metadata.Name} {reason}.");

        private static void Describe(IMutableProperty property, AttributeObjectDefinition attribute)
        {
            if (property.ClrType == typeof(string))
                property.SetMaxLength(ReadColumn(property, attribute).MaxLength);

            if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
            {
                var column = ReadColumn(property, attribute);
                property.SetPrecision(column.Precision ?? property.GetPrecision());
                property.SetScale(column.Scale ?? property.GetScale());
            }
        }

        /// <summary>The column as the generated migrations describe it.</summary>
        private static ColumnOperation ReadColumn(IMutableProperty property, AttributeObjectDefinition attribute)
        {
            var type = attribute.AttributeType;
            var column = new AddColumnOperation
            {
                Table = property.DeclaringType.ClrType.Name,
                Name = attribute.SchemaName,
                ClrType = property.ClrType,
                ColumnType = SqlOption(type, "type")?.GetString() ?? DefaultColumnType(attribute),
                MaxLength = SqlOption(type, "maxLength")?.GetInt32() ?? type.MaxLength,
                Precision = SqlOption(type, "precision")?.GetInt32(),
                Scale = SqlOption(type, "scale")?.GetInt32()
            };

            SqlServerColumnType.Translate(column);

            return column;
        }

        private static string? DefaultColumnType(AttributeObjectDefinition attribute) => attribute.AttributeType.Type.ToLowerInvariant() switch
        {
            "multilinetext" => "nvarchar(max)",
            "text" or "string" when attribute.AttributeType.MaxLength == null => $"nvarchar({(attribute.IsPrimaryField ? 255 : 100)})",
            _ => null
        };

        private static JsonElement? SqlOption(TypeDefinition type, string name) =>
            type.SqlOptions?.TryGetValue(name, out var value) == true && value.ValueKind != JsonValueKind.Null ? value : null;
    }
}
