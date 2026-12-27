using System.Net;
using System.Security.Claims;
using EAVFramework.Configuration;
using EAVFramework.Conformance.Hosting;
using EAVFramework.Conformance.Sources;
using EAVFramework.Endpoints;
using EAVFramework.Endpoints.Query;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>Who may do what, decided by the authorization handlers and services of the app.</summary>
public abstract class PermissionSuite(DataSource source) : ConformanceSuite(source)
{
    protected override void Customize(IEAVFrameworkBuilder builder)
    {
        builder.Services.AddScoped<IPermissionStore<DynamicContext>, GrantStore>();
        builder.Services.AddScoped<IQueryExtender<DynamicContext>, GrantedOrdersOnly>();
    }

    [TestMethod]
    public async Task ACallerWhoIsNotSignedInIsTurnedAway() =>
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await App.ClientFor(TestUser.Anonymous).GetAsync("Categories")).Status);

    [TestMethod]
    public async Task CreatingNeedsTheRole()
    {
        var name = Unique("role");

        var refused = await UserWith("Categories:Update").PostAsync("Categories", new { name });
        var accepted = await UserWith("Categories:Create").PostAsync("Categories", new { name });

        Assert.AreEqual(HttpStatusCode.Unauthorized, refused.Status);
        CollectionAssert.AreEqual(new[] { "NO_CREATE_PERMISSION" }, refused.ErrorCodes);
        Assert.AreEqual(HttpStatusCode.OK, accepted.Status, accepted.Body);
        Assert.AreEqual(1, (await Client.QueryAsync("Categories", $"$filter=name eq '{name}'")).Items.Count);
    }

    [TestMethod]
    public async Task ChangingNeedsTheRole()
    {
        var id = await Client.CreateAsync("Categories", new { name = "Before" });

        var refused = await UserWith("Categories:Create", "Products:Update").PatchAsync("Categories", id, new { name = "Refused" });
        var unchanged = await Client.ReadAsync("Categories", id);
        var accepted = await UserWith("Categories:Update").PatchAsync("Categories", id, new { name = "After" });

        Assert.AreEqual(HttpStatusCode.Unauthorized, refused.Status);
        CollectionAssert.AreEqual(new[] { "NO_UPDATE_PERMISSION" }, refused.ErrorCodes);
        Assert.AreEqual("Before", unchanged.Value<string>("name"));
        Assert.AreEqual(HttpStatusCode.OK, accepted.Status, accepted.Body);
    }

    [TestMethod]
    public async Task ACallerCanAskForItsPermissionsOnACollection()
    {
        var user = new TestUser(Guid.NewGuid());
        await Client.CreateAsync("Grants", new { name = "Categories:Create", user = user.Id });
        await Client.CreateAsync("Grants", new { name = "Categories:Update", user = user.Id });
        await Client.CreateAsync("Grants", new { name = "Products:Create", user = user.Id });
        await Client.CreateAsync("Grants", new { name = "Categories:Create", user = Guid.NewGuid() });

        var body = (await App.ClientFor(user).GetAsync("Categories/permissions")).Require(HttpStatusCode.OK);

        CollectionAssert.AreEqual(new[] { "Categories:Create", "Categories:Update" }, body["permissions"]!.Select(name => (string?)name).ToArray());
    }

    [TestMethod]
    public async Task TheAppDecidesWhichRecordsACallerSees()
    {
        var user = new TestUser(Guid.NewGuid());
        var name = Unique("order");
        var ids = new List<Guid>();
        foreach (var suffix in new[] { "a", "b", "c" })
            ids.Add(await Client.CreateAsync("Orders", new { name = $"{name}-{suffix}" }));
        await Client.CreateAsync("Grants", new { name = $"{name}-b", user = user.Id });

        var seen = await App.ClientFor(user).QueryAsync("Orders", "$orderby=name&$count=true");

        Assert.AreEqual($"{name}-b", seen.List("name"));
        Assert.AreEqual(1, seen.Count);
        Assert.AreEqual(HttpStatusCode.NotFound, (await App.ClientFor(user).GetAsync($"Orders/records/{ids[0]}")).Status);
        Assert.AreEqual(HttpStatusCode.OK, (await App.ClientFor(user).GetAsync($"Orders/records/{ids[1]}")).Status);
    }

    private EavClient UserWith(params string[] roles) => App.ClientFor(new TestUser(Guid.NewGuid(), roles));

    private static IQueryable<IGrant> GrantsOf(DynamicContext context, ClaimsPrincipal user)
    {
        var caller = Guid.Parse(user.FindFirstValue("sub")!);
        return ((IQueryable<IGrant>)context.Set(context.GetEntityType("Grants"))).Where(grant => grant.User == caller);
    }

    /// <summary>Reads the permissions of a user from records, as the security model of an app does.</summary>
    private sealed class GrantStore(EAVDBContext<DynamicContext> context) : IPermissionStore<DynamicContext>
    {
        public IQueryable<string> GetPermissions(ClaimsPrincipal user, EAVResource resource) => GrantsOf(context.Context, user)
            .Where(grant => grant.Name.StartsWith(resource.EntityCollectionSchemaName + ":"))
            .OrderBy(grant => grant.Name)
            .Select(grant => grant.Name);
    }

    /// <summary>Shows a user without all rights only the orders that a grant names.</summary>
    private sealed class GrantedOrdersOnly : IQueryExtender<DynamicContext>
    {
        public IQueryable ApplyTo(IQueryable metadataQuerySet, QueryContext<DynamicContext> context)
        {
            var user = context.Request.HttpContext.User;
            if (context.Type != context.Context.GetEntityType("Orders") || user.IsInRole("*"))
                return metadataQuerySet;

            var grants = GrantsOf(context.Context, user);
            return ((IQueryable<IHaveName>)metadataQuerySet).Where(order => grants.Any(grant => grant.Name == order.Name));
        }
    }
}
