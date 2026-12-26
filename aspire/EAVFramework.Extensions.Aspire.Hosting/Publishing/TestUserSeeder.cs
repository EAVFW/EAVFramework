#nullable enable

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// Adds test users and their roles to a database. It only adds what is missing, so it can run on every start.
    /// A role that the app does not have is made without permissions.
    /// </summary>
    /// <param name="usersEntity">The collection name of the entity of users.</param>
    /// <param name="owner">The identity that owns the new records.</param>
    internal sealed class TestUserSeeder(DynamicContext context, string usersEntity, Guid owner, ILogger logger)
    {
        private const string RolesEntity = "SecurityRoles";
        private const string AssignmentsEntity = "SecurityRoleAssignments";

        public async Task SeedAsync(IReadOnlyList<TestUser> users, CancellationToken cancellationToken)
        {
            var roles = await ReadRolesAsync(cancellationToken);

            foreach (var user in users)
            {
                var userId = await FindUserAsync(user.Email, cancellationToken) ?? await AddUserAsync(user, cancellationToken);
                await AddRolesAsync(user, userId, roles, cancellationToken);
            }

            logger.LogInformation("[EAVFW TEST USERS READY] {Emails}", string.Join(", ", users.Select(user => user.Email)));
        }

        private async Task<Dictionary<string, Guid>> ReadRolesAsync(CancellationToken cancellationToken)
        {
            var roles = await Query(RolesEntity)
                .Select(role => new { Id = EF.Property<Guid>(role, "Id"), Name = EF.Property<string>(role, "Name") })
                .ToListAsync(cancellationToken);

            return roles.Where(role => role.Name is not null).GroupBy(role => role.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);
        }

        private async Task<Guid?> FindUserAsync(string email, CancellationToken cancellationToken)
        {
            // Not every database ignores case by itself.
            var lowered = email.ToLowerInvariant();

            return await Query(usersEntity)
                .Where(user => EF.Property<string>(user, "Email").ToLower() == lowered)
                .Select(user => (Guid?)EF.Property<Guid>(user, "Id"))
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<Guid> AddUserAsync(TestUser user, CancellationToken cancellationToken)
        {
            var id = await AddAsync(usersEntity, new JObject { ["name"] = user.Name, ["email"] = user.Email }, cancellationToken);
            logger.LogInformation("Added the test user {Email}", user.Email);
            return id;
        }

        private async Task AddRolesAsync(TestUser user, Guid userId, Dictionary<string, Guid> roles, CancellationToken cancellationToken)
        {
            var existing = await Query(AssignmentsEntity)
                .Where(assignment => EF.Property<Guid>(assignment, "IdentityId") == userId)
                .Select(assignment => EF.Property<Guid>(assignment, "SecurityRoleId"))
                .ToListAsync(cancellationToken);

            foreach (var role in user.Roles)
            {
                if (!roles.TryGetValue(role, out var roleId))
                {
                    roleId = await AddAsync(RolesEntity, new JObject { ["name"] = role }, cancellationToken);
                    logger.LogWarning("Made the role '{Role}' for the test user {Email}, because the app had only these roles: {Roles}. " +
                        "The new role has no permissions. Give it permissions in the app, or correct the name in the file with test users",
                        role, user.Email, string.Join(", ", roles.Keys.Order().Select(name => $"'{name}'")));
                    roles.Add(role, roleId);
                }

                if (existing.Contains(roleId))
                    continue;

                await AddAsync(AssignmentsEntity, new JObject { ["identityid"] = userId, ["securityroleid"] = roleId }, cancellationToken);
                logger.LogInformation("Gave the test user {Email} the role '{Role}'", user.Email, role);
            }
        }

        private async Task<Guid> AddAsync(string entity, JObject record, CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid();
            record["id"] = id;
            record["createdon"] = record["modifiedon"] = DateTime.UtcNow;
            record["createdbyid"] = record["modifiedbyid"] = record["ownerid"] = owner;

            context.Add(record.ToObject(TypeOf(entity))!);
            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
            return id;
        }

        private IQueryable<object> Query(string entity) => (IQueryable<object>)context.Set(TypeOf(entity));

        // The types of the context, and not of its manager: EF Core keeps the model of an earlier context.
        private Type TypeOf(string entity) =>
            context.Model.GetEntityTypes().FirstOrDefault(type => type.GetTableName() == entity)?.ClrType
                ?? throw new InvalidOperationException($"The model has no entity '{entity}', so it cannot have test users.");
    }
}
