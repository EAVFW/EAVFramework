using System;

namespace EAVFramework.Endpoints
{
    /// <summary>Finds the entity that the path of a request names. A name that is not in the model answers 404.</summary>
    internal static class EntityNames
    {
        /// <summary>The names a query may use: spaces are ignored.</summary>
        public static bool HasQueryableEntity(this DynamicContext context, string collectionSchemaName) =>
            context.EnsureModelCreated().EntityDTOs.ContainsKey(collectionSchemaName.Replace(" ", ""));

        /// <summary>The names a record is saved with.</summary>
        public static bool HasEntity(this EAVDBContext context, string collectionSchemaName) =>
            context.GetEntityType(collectionSchemaName) is not null;
    }
}
