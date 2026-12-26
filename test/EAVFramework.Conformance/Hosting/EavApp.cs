using System.Security.Claims;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Sources;
using EAVFramework.Endpoints;
using EAVFramework.Hosting;
using EAVFramework.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Hosting;

/// <summary>
/// An app built on the framework: manifest, database, endpoints and plugins, served by an in-memory test
/// server. Everything a suite does goes through <see cref="ClientFor"/> or <see cref="SaveAsync"/>.
/// </summary>
public sealed class EavApp : IAsyncDisposable
{
    // The framework registers its OData functions for the whole process, which works once.
    private static readonly Lazy<IServiceCollection> ODataServices = new(() => new ServiceCollection().AddEAVOdata<DynamicContext>());

    private readonly IHost host;

    private EavApp(IHost host) => this.host = host;

    /// <summary>Starts the app and migrates its database to the newest manifest.</summary>
    /// <param name="database">The database; it may hold the tables and data of an older manifest.</param>
    /// <param name="manifests">The enriched manifests, newest first.</param>
    /// <param name="customize">Adds plugins and services the way an app does in its startup.</param>
    /// <param name="configure">Further settings of Entity Framework.</param>
    public static async Task<EavApp> StartAsync(TestDatabase database, IEnumerable<JToken> manifests,
        Action<IEAVFrameworkBuilder>? customize = null, Action<DbContextOptionsBuilder>? configure = null)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services => ConfigureServices(services, database, manifests.ToArray(), customize, configure))
                .Configure(Configure))
            .Build();

        var app = new EavApp(host);
        try
        {
            await app.WithContextAsync(context => context.MigrateAsync());
            await host.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    public EavClient ClientFor(TestUser user) => new(host.GetTestClient(), user);

    /// <summary>Saves records in one unit of work from server code, as a plugin or a background job does.</summary>
    public async Task SaveAsync(TestUser user, Action<EAVDBContext<DynamicContext>> change) =>
        await WithContextAsync(async context =>
        {
            change(context);
            var operation = await context.SaveChangesAsync(user.ToPrincipal());
            if (operation.Errors.Any())
                throw new InvalidOperationException(string.Join(", ", operation.Errors.Select(error => error.Code)));
        });

    public async Task WithContextAsync(Func<EAVDBContext<DynamicContext>, Task> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<EAVDBContext<DynamicContext>>());
    }

    public async ValueTask DisposeAsync()
    {
        await host.StopAsync();
        host.Dispose();
    }

    private static void ConfigureServices(IServiceCollection services, TestDatabase database, JToken[] manifests,
        Action<IEAVFrameworkBuilder>? customize, Action<DbContextOptionsBuilder>? configure)
    {
        services.AddRouting();
        services.AddAuthentication(TestAuthenticationHandler.Scheme)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.Scheme, null);
        services.AddAuthorizationBuilder()
            .AddPolicy("EAVAuthorizationPolicy", policy => policy.RequireAuthenticatedUser());
        services.AddSingleton<IAuthorizationHandler, RolePermissionHandler>();

        services.AddOptions<DynamicContextOptions>().Configure(options =>
        {
            options.Manifests = manifests;
            options.Schema = database.Schema;
            options.EnableDynamicMigrations = true;
            options.Namespace = "EAVFramework.Conformance.Model";
            options.DTOAssembly = typeof(EavApp).Assembly;
            options.DTOBaseInterfaces = [typeof(IHaveName), typeof(IGrant)];
        });

        // The context type is the same in every app of the run, so each app keeps its model in a cache of its own.
        // Entity Framework builds its internal services per cache and warns when a process has many of them.
        var modelCache = new MemoryCache(new MemoryCacheOptions());
        services.AddDbContext<DynamicContext>(options =>
        {
            database.Source.Configure(options, database.ConnectionString, database.Schema);
            options.UseMemoryCache(modelCache);
            options.ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning));
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
            configure?.Invoke(options);
        });

        var builder = services.AddEAVFramework<DynamicContext>(database.Schema);
        foreach (var service in ODataServices.Value)
            services.Add(service);

        customize?.Invoke(builder);
    }

    private static void Configure(IApplicationBuilder app)
    {
        app.UseMiddleware<ExceptionResponseMiddleware>();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints => endpoints.MapEAVFrameworkRoutes<DynamicContext>());
    }
}
