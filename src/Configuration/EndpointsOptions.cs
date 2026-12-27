using Microsoft.AspNetCore.Builder;
using System;

namespace EAVFramework.Configuration
{
    public class PatchEndpointOptions
    {
        public bool AllowUnknownData { get; set; } = true;
        public bool LogWarningForUnknownData { get; set; } = true;
    }
    /// <summary>
    /// Configures which endpoints are enabled or disabled.
    /// </summary>
    public class EndpointsOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether the QueryRecords endpoint is enabled.
        /// </summary>
        /// <value>
        /// <c>true</c> if the authorize endpoint is enabled; otherwise, <c>false</c>.
        /// </value>
        public bool EnableQueryRecordsEndpoint { get; set; } = true;

        /// <summary>
        /// Answers a save that the database refuses with status 409 and an error code that is the same on every data
        /// source: <c>err-duplicate-key</c>, <c>err-foreign-key</c> or <c>err-conflict</c>. Without it, the exception
        /// goes on to the app.
        /// </summary>
        public bool AnswerSaveFailures { get; set; }

        public PatchEndpointOptions PatchEndpointOptions { get; set; } = new PatchEndpointOptions();

        public Action<IEndpointConventionBuilder> EndpointConfiguration { get; set; }

        public Action<IEndpointConventionBuilder> EndpointAuthorizationConfiguration { get; set; } = DefaultEndpointAuthorizationConfiguration;

        private static void DefaultEndpointAuthorizationConfiguration(IEndpointConventionBuilder obj)
        {
            obj.RequireAuthorization("EAVAuthorizationPolicy");
        }

        public EndpointsOptions AllowAnonymous()
        {
            EndpointAuthorizationConfiguration = null;
            return this;
        }
    }
}
