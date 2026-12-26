#nullable enable

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Gives an app people to sign in as during development.
    /// </summary>
    public static class TestUserBuilderExtensions
    {
        /// <summary>
        /// Reads the test users from a file next to the AppHost. The list is empty when the AppHost publishes, and
        /// when its environment is not Development.
        /// </summary>
        /// <param name="path">The file, relative to the AppHost.</param>
        /// <exception cref="DistributedApplicationException">The file is missing or not right. The message says what to correct.</exception>
        public static IReadOnlyList<TestUser> ReadTestUsers(this IDistributedApplicationBuilder builder, string path = "testusers.json") =>
            AllowsTestUsers(builder) ? TestUserFile.Read(Path.GetFullPath(path, builder.AppHostDirectory)) : [];

        /// <summary>
        /// Adds the users to the database each time the app starts, after the tables are made. A user that exists is
        /// kept, and gets the roles that are missing. It does nothing when the AppHost publishes, and when its
        /// environment is not Development.
        /// </summary>
        /// <param name="builder">The app, or its model.</param>
        public static IResourceBuilder<T> WithTestUsers<T>(this IResourceBuilder<T> builder, IEnumerable<TestUser> users)
            where T : IResource
        {
            var application = builder.ApplicationBuilder;

            if (AllowsTestUsers(application))
                return builder.WithAnnotation(new TestUsersAnnotation(users.ToArray()));

            if (application.ExecutionContext.IsRunMode)
                application.Eventing.Subscribe<BeforeStartEvent>((@event, _) =>
                {
                    @event.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(TestUserBuilderExtensions)).LogInformation(
                        "No test users are added to {ResourceName}, because the environment of the AppHost is {Environment} and not Development",
                        builder.Resource.Name, application.Environment.EnvironmentName);
                    return Task.CompletedTask;
                });

            return builder;
        }

        private static bool AllowsTestUsers(IDistributedApplicationBuilder builder) =>
            builder.ExecutionContext.IsRunMode && builder.Environment.IsDevelopment();
    }
}
