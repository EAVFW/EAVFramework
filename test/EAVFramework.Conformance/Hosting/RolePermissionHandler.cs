using EAVFramework.Endpoints;
using Microsoft.AspNetCore.Authorization;

namespace EAVFramework.Conformance.Hosting;

/// <summary>Grants create and update to users with the matching role; see <see cref="TestUser"/>.</summary>
public sealed class RolePermissionHandler : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        foreach (var requirement in context.PendingRequirements.ToArray())
        {
            var role = requirement switch
            {
                CreateRecordRequirement create => $"{create.EntityCollectionSchemaName}:Create",
                UpdateRecordRequirement update => $"{update.EntityName}:Update",
                _ => null
            };

            if (role is not null && (context.User.IsInRole(role) || context.User.IsInRole(TestUser.AllPermissions)))
                context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
