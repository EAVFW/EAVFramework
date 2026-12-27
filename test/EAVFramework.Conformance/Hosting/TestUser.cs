using System.Security.Claims;

namespace EAVFramework.Conformance.Hosting;

/// <summary>The caller of a request. A role is the right to one operation on one collection, such as <c>Orders:Create</c>.</summary>
public sealed record TestUser(Guid Id, params string[] Roles)
{
    public const string AllPermissions = "*";

    public static TestUser Administrator { get; } = new(new Guid("6a0c9f0e-52f5-4c1c-8f0b-0c1f2a3b4c5d"), AllPermissions);

    /// <summary>A caller who is not signed in.</summary>
    public static TestUser Anonymous { get; } = new(Guid.Empty);

    public ClaimsPrincipal ToPrincipal() => new(new ClaimsIdentity(
        [new Claim("sub", Id.ToString()), .. Roles.Select(role => new Claim("role", role))],
        TestAuthenticationHandler.Scheme, "sub", "role"));
}
