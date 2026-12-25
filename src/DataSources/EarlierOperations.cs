#nullable enable

using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace EAVFramework.DataSources
{
    /// <summary>
    /// The adapted operations that come before each migration. Nothing is generated until it is asked for.
    /// </summary>
    internal sealed class EarlierOperations
    {
        private readonly Lazy<Dictionary<TypeInfo, MigrationOperation[]>> _earlier;

        /// <param name="migrations">All migrations by key.</param>
        /// <param name="create">Creates a migration, given the operations that come before it.</param>
        public EarlierOperations(IReadOnlyDictionary<string, TypeInfo> migrations,
            Func<TypeInfo, IEnumerable<MigrationOperation>, Migration> create)
        {
            _earlier = new(() => Replay(migrations, create));
        }

        public IEnumerable<MigrationOperation> Before(TypeInfo migration)
        {
            foreach (var operation in _earlier.Value[migration])
                yield return operation;
        }

        private static Dictionary<TypeInfo, MigrationOperation[]> Replay(IReadOnlyDictionary<string, TypeInfo> migrations,
            Func<TypeInfo, IEnumerable<MigrationOperation>, Migration> create)
        {
            var earlier = new Dictionary<TypeInfo, MigrationOperation[]>();
            var operations = Array.Empty<MigrationOperation>();

            foreach (var migration in migrations.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Value))
            {
                earlier.Add(migration, operations);
                operations = operations.Concat(create(migration, operations).UpOperations).ToArray();
            }

            return earlier;
        }
    }
}
