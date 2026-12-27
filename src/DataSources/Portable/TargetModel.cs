#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Linq;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// Describes tables as an EF Core model, with one entity type per table. A provider that cannot alter a table
    /// uses it to create the table again.
    /// </summary>
    internal static class TargetModel
    {
        public static void Describe(ModelBuilder modelBuilder, MigratedTables tables)
        {
            foreach (var table in tables.All)
                AddTable(modelBuilder, table);

            foreach (var table in tables.All)
            {
                foreach (var key in table.ForeignKeys.Values)
                    AddForeignKey(modelBuilder, table, key);
                foreach (var index in table.Indexes.Values)
                    modelBuilder.Entity(table.Name).HasIndex(index.Columns, index.Name).IsUnique(index.IsUnique);
            }
        }

        private static void AddTable(ModelBuilder modelBuilder, MigratedTable table)
        {
            var entity = modelBuilder.Entity(table.Name);
            entity.ToTable(table.Name);

            foreach (var column in table.Columns.Values)
                AddColumn(entity, column);

            if (table.PrimaryKey is { } key)
                entity.HasKey(key.Columns).HasName(key.Name);
        }

        private static void AddColumn(EntityTypeBuilder entity, ColumnOperation column)
        {
            var clrType = column.IsNullable && column.ClrType.IsValueType && Nullable.GetUnderlyingType(column.ClrType) == null
                ? typeof(Nullable<>).MakeGenericType(column.ClrType)
                : column.ClrType;
            var property = entity.Property(clrType, column.Name).IsRequired(!column.IsNullable).HasComment(column.Comment);

            if (column.ColumnType is { } type)
                property.HasColumnType(type);
            if (column.MaxLength is { } length)
                property.HasMaxLength(length);
            if (column.Precision is { } precision)
                property.HasPrecision(precision, column.Scale ?? 0);
            if (column.Collation is { } collation)
                property.UseCollation(collation);
            if (column.DefaultValue is { } value)
                property.HasDefaultValue(value);
            if (column.DefaultValueSql is { } sql)
                property.HasDefaultValueSql(sql);
            if (column.ComputedColumnSql is { } computed)
                property.HasComputedColumnSql(computed, column.IsStored);
        }

        private static void AddForeignKey(ModelBuilder modelBuilder, MigratedTable table, AddForeignKeyOperation key)
        {
            if (modelBuilder.Model.FindEntityType(key.PrincipalTable) == null)
                AddExternalTable(modelBuilder, table, key);

            modelBuilder.Entity(table.Name).HasOne(key.PrincipalTable, null).WithMany()
                .HasForeignKey(key.Columns).HasConstraintName(key.Name).OnDelete(ToDeleteBehavior(key.OnDelete));
        }

        /// <summary>An external entity has its table in the migrations of another app. Only its key is known here.</summary>
        private static void AddExternalTable(ModelBuilder modelBuilder, MigratedTable table, AddForeignKeyOperation key)
        {
            var entity = modelBuilder.Entity(key.PrincipalTable);
            entity.ToTable(key.PrincipalTable, external => external.ExcludeFromMigrations());

            var principalColumns = key.PrincipalColumns ?? key.Columns;
            foreach (var (principal, column) in principalColumns.Zip(key.Columns))
                entity.Property(table.Columns[column].ClrType, principal).IsRequired();
            entity.HasKey(principalColumns);
        }

        private static DeleteBehavior ToDeleteBehavior(ReferentialAction action) => action switch
        {
            ReferentialAction.Cascade => DeleteBehavior.Cascade,
            ReferentialAction.SetNull => DeleteBehavior.SetNull,
            ReferentialAction.Restrict => DeleteBehavior.Restrict,
            _ => DeleteBehavior.NoAction
        };
    }
}
