using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Lifecycle;
using EAVFramework.Configuration;
using EAVFramework.DataSources;
using EAVFW.Extensions.SecurityModel;
using System;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Connects an app and its model to a database of any <see cref="IEAVDataSource"/>.
    /// </summary>
    public static class DataSourceBuilderExtensions
    {
        /// <summary>
        /// Chooses the database of the app. Called by the method of each data source, before <c>WithEAVModel</c>.
        /// </summary>
        /// <param name="schema">The database schema of the model, the same as in the <c>DynamicContextOptions</c> of the app.</param>
        public static IResourceBuilder<ProjectResource> WithEAVDatabase(
            this IResourceBuilder<ProjectResource> builder,
            IResourceBuilder<IResourceWithConnectionString> database,
            IEAVDataSource dataSource,
            string schema = "dbo") =>
            builder.WithAnnotation(new EAVDatabaseAnnotation(database, dataSource, schema), ResourceAnnotationMutationBehavior.Replace);

        /// <summary>
        /// Publishes the model to a database: creates it, brings the tables up to the latest manifest on every
        /// start, and adds the permissions and the first administrator.
        /// </summary>
        public static IResourceBuilder<EAVFWModelProjectResource> PublishTo(
            this IResourceBuilder<EAVFWModelProjectResource> builder,
            IResourceBuilder<IResourceWithConnectionString> target,
            IEAVDataSource dataSource,
            string administratorEmail, Guid initialAdministratorUserId, string username,
            string schema = "dbo", string systemUsersTableName = "SystemUsers")
        {
            builder.ApplicationBuilder.Services.TryAddEventingSubscriber<PublishEAVFWProjectLifecycleHook>();

            return builder.WithAnnotation(new TargetDatabaseResourceAnnotation(target.Resource, dataSource)
            {
                InitialEmail = administratorEmail,
                InitialIdentity = initialAdministratorUserId,
                InitialUsername = username,
                UserPrincipalName = username.Replace(" ", ""),
                Schema = schema,
                SystemUsersTableName = systemUsersTableName,
            }, ResourceAnnotationMutationBehavior.Replace);
        }

        /// <summary>
        /// Creates the model of the app, publishes it to the database, and starts the app when that is done.
        /// </summary>
        public static IResourceBuilder<ProjectResource> WithEAVModel<TModel, TContext, TIdentity, TSignin>(
            this IResourceBuilder<ProjectResource> builder,
            string modelName,
            IResourceBuilder<IResourceWithConnectionString> database,
            IEAVDataSource dataSource,
            string initialEmail,
            Guid initialIdentity,
            string initialUsername,
            string schema = "dbo")
            where TModel : IProjectMetadata, new()
            where TContext : DynamicContext
            where TIdentity : DynamicEntity, IIdentity
            where TSignin : DynamicEntity, ISigninRecord, new()
        {
            var model = builder.ApplicationBuilder
                .AddEAVFWModel<TModel>(modelName)
                .PublishTo(database, dataSource, initialEmail, initialIdentity, initialUsername, schema)
                .WithSinginToken<TContext, TIdentity, TSignin>()
                .WithParentRelationship(builder);

            return builder
                .WithReference(database, "ApplicationDB")
                .WaitForCompletion(model);
        }
    }
}
