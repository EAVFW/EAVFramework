#nullable enable

using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Buffers.Binary;
using System.Linq;
using System.Threading;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// The row version where the database has none: 8 bytes, as in SQL Server, that grow with every save.
    /// They are in big-endian order, so that they can be read as a number.
    /// </summary>
    internal static class RowVersion
    {
        private static long _last;

        public static bool IsRowVersion(IReadOnlyProperty property) =>
            property.IsConcurrencyToken && property.ClrType == typeof(byte[]);

        /// <summary>Tells EF Core that the value comes from the framework and not from the database.</summary>
        public static void LeaveToTheFramework(IMutableProperty property)
        {
            property.ValueGenerated = ValueGenerated.Never;
            property.SetBeforeSaveBehavior(PropertySaveBehavior.Save);
            property.SetAfterSaveBehavior(PropertySaveBehavior.Save);
        }

        /// <summary>Gives a record that is about to be saved its next version.</summary>
        public static void Renew(EntityEntry entry)
        {
            foreach (var property in entry.Properties.Where(property => IsRowVersion(property.Metadata)))
            {
                var bytes = new byte[sizeof(long)];
                BinaryPrimitives.WriteInt64BigEndian(bytes, Next(property.OriginalValue as byte[]));
                property.CurrentValue = bytes;
            }
        }

        /// <summary>
        /// The time, or one more than the version of the record and the last version given out by this process,
        /// when the clock has not moved past them.
        /// </summary>
        private static long Next(byte[]? original)
        {
            var smallest = original?.Length == sizeof(long) ? BinaryPrimitives.ReadInt64BigEndian(original) + 1 : 0;

            while (true)
            {
                var last = Interlocked.Read(ref _last);
                var next = Math.Max(Math.Max(DateTime.UtcNow.Ticks, last + 1), smallest);
                if (Interlocked.CompareExchange(ref _last, next, last) == last)
                    return next;
            }
        }
    }
}
