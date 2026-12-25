#nullable enable

using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.DTO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFramework.DataSources.Portable
{
    /// <summary>
    /// Writes the script that adds the permissions of all entities and the first administrator. Every statement adds
    /// one row if it is missing, so the script needs no variables and can run again after each upgrade.
    /// </summary>
    /// <remarks>
    /// The administrator is added as long as the group of administrators has no members, and becomes the first one.
    /// </remarks>
    internal sealed class PortablePermissionGenerator : IManifestPermissionGenerator
    {
        private const string RoleName = "System Administrator";

        private static readonly string[] Actions = { "Read", "Update", "Create", "Delete", "Share", "Assign" };

        private readonly PortableSchema _sql;
        private readonly string _databaseSchema;
        private readonly string _group;
        private readonly string _user;
        private readonly string _userName;
        private readonly string _userEmail;

        public PortablePermissionGenerator(PortableSchema sql, IParameterGenerator parameters)
        {
            _sql = sql;
            _databaseSchema = parameters.GetParameter("DBSchema", false);
            _group = sql.ToId(parameters.GetParameter("SystemAdminSecurityGroupId"));
            _user = sql.ToId(parameters.GetParameter("UserGuid"));
            _userName = parameters.GetParameter("UserName");
            _userEmail = parameters.GetParameter("UserEmail");
        }

        public Task<string> CreateInitializationScript(ManifestDefinition model, string systemUserEntity)
        {
            var statements = AddAdministrator(model, systemUserEntity).Concat(model.Entities.Values.SelectMany(AddPermissions));

            return Task.FromResult(string.Join("\n", statements) + "\n");
        }

        private IEnumerable<string> AddAdministrator(ManifestDefinition model, string systemUserEntity)
        {
            const string groupName = "'System Administrator Group'";
            var noMembers = Missing("SecurityGroupMembers", $"\"SecurityGroupId\" = {_group}");
            var userIsMissing = $"{noMembers} AND {MissingId(systemUserEntity, _user)}";

            if (model.Entities["Identity"].MappingStrategy == MappingStrategy.TPT)
            {
                yield return Insert("Identities", MissingId("Identities", _group), Audited(("Id", _group), ("Name", groupName)));
                yield return Insert("SecurityGroups", MissingId("SecurityGroups", _group), ("Id", _group));
                yield return Insert("Identities", $"{noMembers} AND {MissingId("Identities", _user)}",
                    Audited(("Id", _user), ("Name", _userName)));
                yield return Insert(systemUserEntity, userIsMissing, ("Id", _user), ("Email", _userEmail));
            }
            else
            {
                yield return Insert("SecurityGroups", MissingId("SecurityGroups", _group), Audited(("Id", _group), ("Name", groupName)));
                yield return Insert(systemUserEntity, userIsMissing,
                    Audited(("Id", _user), ("Email", _userEmail), ("Name", _userName)));
            }

            yield return Insert("SecurityRoles", MissingName("SecurityRoles", RoleName),
                Audited(("Id", _sql.NewId), ("Name", Text(RoleName)), ("Description", "'Access to all permissions'")));

            yield return Insert("SecurityRoleAssignments",
                $"{noMembers} AND {Missing("SecurityRoleAssignments", $"\"IdentityId\" = {_group} AND \"SecurityRoleId\" = {IdOf("SecurityRoles", RoleName)}")}",
                Audited(("Id", _sql.NewId), ("IdentityId", _group), ("SecurityRoleId", IdOf("SecurityRoles", RoleName))));

            // Last, because the statements above look at whether there are members.
            yield return Insert("SecurityGroupMembers", noMembers,
                Audited(("Id", _sql.NewId), ("IdentityId", _user), ("SecurityGroupId", _group)));
        }

        private IEnumerable<string> AddPermissions(EntityDefinition entity)
        {
            foreach (var action in Actions)
            {
                var global = $"{entity.CollectionSchemaName}{action}Global";
                yield return AddPermission(entity, global, $"Global {action}");
                yield return AddRolePermission($"{RoleName} - {entity.CollectionSchemaName} - {action}Global", global);
                yield return AddPermission(entity, $"{entity.CollectionSchemaName}{action}", action);
            }
        }

        private string AddPermission(EntityDefinition entity, string permission, string description) =>
            Insert("Permissions", MissingName("Permissions", permission),
                Audited(("Id", _sql.NewId), ("Name", Text(permission)), ("Description", Text($"{description} access to {entity.PluralName}"))));

        private string AddRolePermission(string name, string permission) =>
            Insert("SecurityRolePermissions", MissingName("SecurityRolePermissions", name),
                Audited(("Id", _sql.NewId), ("Name", Text(name)),
                    ("PermissionId", IdOf("Permissions", permission)), ("SecurityRoleId", IdOf("SecurityRoles", RoleName))));

        private string Insert(string table, string condition, params (string Column, string Value)[] values) =>
            $"INSERT INTO {Table(table)} ({string.Join(", ", values.Select(value => PortableSchema.Quote(value.Column)))}) " +
            $"SELECT {string.Join(", ", values.Select(value => value.Value))} WHERE {condition};";

        private (string Column, string Value)[] Audited(params (string Column, string Value)[] values) => values.Concat(new[]
        {
            ("ModifiedOn", "CURRENT_TIMESTAMP"), ("CreatedOn", "CURRENT_TIMESTAMP"),
            ("CreatedById", _group), ("ModifiedById", _group), ("OwnerId", _group)
        }).ToArray();

        private string Missing(string table, string condition) => $"NOT EXISTS (SELECT 1 FROM {Table(table)} WHERE {condition})";

        private string MissingId(string table, string id) => Missing(table, $"\"Id\" = {id}");

        private string MissingName(string table, string name) => Missing(table, $"\"Name\" = {Text(name)}");

        private string IdOf(string table, string name) => $"(SELECT \"Id\" FROM {Table(table)} WHERE \"Name\" = {Text(name)})";

        private string Table(string name) => _sql.QuoteTable(_databaseSchema, name);

        private static string Text(string value) => $"'{value.Replace("'", "''")}'";
    }
}
