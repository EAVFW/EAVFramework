#nullable enable

using Aspire.Hosting.ApplicationModel;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// The test users of an app or a model. It is only added when the AppHost runs in development.
    /// </summary>
    internal sealed record TestUsersAnnotation(IReadOnlyList<TestUser> Users) : IResourceAnnotation
    {
        /// <summary>Finds the users given to the model, and to the apps that wait for it.</summary>
        public static IReadOnlyList<TestUser> Find(DistributedApplicationModel application, EAVFWModelProjectResource model) =>
            application.Resources
                .Where(resource => resource == model || resource.Annotations.OfType<WaitAnnotation>().Any(wait => wait.Resource == model))
                .SelectMany(resource => resource.Annotations.OfType<TestUsersAnnotation>())
                .SelectMany(annotation => annotation.Users)
                .ToArray();
    }
}
