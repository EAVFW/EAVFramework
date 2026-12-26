#nullable enable

using System.Collections.Generic;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// A person to sign in as during development.
    /// </summary>
    /// <param name="Name">The name shown in the app.</param>
    /// <param name="Email">The address the person signs in with.</param>
    /// <param name="JobTitle">What the person does. A sign-in page can show it under the name.</param>
    /// <param name="Roles">The names of the security roles the person has in the app.</param>
    public sealed record TestUser(string Name, string Email, string JobTitle, IReadOnlyList<string> Roles);
}
