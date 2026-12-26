using System.Net;
using System.Security.Claims;
using EAVFramework.Authentication;
using EAVFramework.Authentication.Passwordless;
using EAVFramework.Configuration;
using EAVFramework.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

/// <summary>A sign-in that fails ends on the login page with the reason in its address.</summary>
[TestClass]
public class SignInErrorTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    [TestMethod]
    public async Task AProviderThatCannotStartSendsTheUserToTheLoginPage()
    {
        await using var app = await SignInApp.StartAsync(new FakeProvider
        {
            Start = new OnAuthenticateResult { ErrorCode = "server_error", ErrorSubCode = "not_configured", ErrorMessage = "Not set up & ready" },
        });

        Assert.AreEqual(
            "/app/account/login?provider=fake&error=server_error&error_subcode=not_configured&error_message=Not%20set%20up%20%26%20ready",
            await app.LocationAfterAsync(HttpMethod.Get, "/app/.auth/login/fake"));
    }

    /// <summary>The database takes no sign-in without a user, so storing one would fail before the user gets an answer.</summary>
    [TestMethod]
    [DataRow("?email=nobody%40example.test&redirectUri=%2F")]
    [DataRow("")]
    public async Task AMailAddressWithoutAUserSendsTheUserToTheLoginPage(string query)
    {
        await using var app = await SignInApp.StartAsync(new PasswordlessEasyAuthProvider());

        StringAssert.StartsWith(
            await app.LocationAfterAsync(HttpMethod.Get, $"/app/.auth/login/passwordless{query}"),
            "/app/account/login?provider=passwordless&error=access_denied&error_subcode=user_not_found");
    }

    [TestMethod]
    public async Task AProviderThatRefusesTheAnswerSendsTheUserToTheLoginPage()
    {
        await using var app = await SignInApp.StartAsync(new FakeProvider
        {
            Callback = new OnCallBackResult { ErrorCode = "access_denied", ErrorSubCode = "cancelled" },
        });

        Assert.AreEqual(
            "/app/account/login?provider=fake&error=access_denied&error_subcode=cancelled",
            await app.LocationAfterAsync(HttpMethod.Post, "/app/.auth/login/fake/callback"));
    }

    [TestMethod]
    public async Task AnUnknownSignInSendsTheUserToTheLoginPage()
    {
        await using var app = await SignInApp.StartAsync(new FakeProvider());

        StringAssert.Contains(
            await app.LocationAfterAsync(HttpMethod.Post, $"/app/.auth/login/fake/callback?token={Token}"),
            "/app/account/login?provider=fake&error=invalid_request&error_subcode=sign_in_not_found");
    }

    [TestMethod]
    [DataRow("/app/account/login/callback", "error_subcode=sign_in_not_found")]
    [DataRow("/app/account/login/callback?provider=fake&error=access_denied&error_subcode=user_not_found", "error_subcode=user_not_found")]
    public async Task TheLastStepOfASignInSendsErrorsToTheLoginPage(string address, string expected)
    {
        await using var app = await SignInApp.StartAsync(new FakeProvider());

        var location = await app.LocationAfterAsync(HttpMethod.Get, address);

        StringAssert.StartsWith(location, "/app/account/login?");
        StringAssert.Contains(location, expected);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("00000000-0000-0000-0000-000000000000")]
    public async Task AnEmptyIdIsNotSignedIn(string subject)
    {
        await using var app = await SignInApp.StartAsync(FakeProvider.For(subject));

        await app.LocationAfterAsync(HttpMethod.Post, "/app/.auth/login/fake/callback");
        var location = await app.LocationAfterAsync(HttpMethod.Get, "/app/account/login/callback");

        StringAssert.Contains(location, "error_subcode=user_not_found");
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await app.SendAsync(HttpMethod.Get, "/app/.auth/me")).StatusCode);
    }

    [TestMethod]
    public async Task AUserIsSignedIn()
    {
        await using var app = await SignInApp.StartAsync(FakeProvider.For(Guid.NewGuid().ToString()));

        await app.LocationAfterAsync(HttpMethod.Post, "/app/.auth/login/fake/callback");
        var location = await app.LocationAfterAsync(HttpMethod.Get, "/app/account/login/callback");

        Assert.AreEqual("https://app.example.test/app", location);
        Assert.AreEqual(HttpStatusCode.OK, (await app.SendAsync(HttpMethod.Get, "/app/.auth/me")).StatusCode);
    }

    [TestMethod]
    [DataRow("/app/account/login?idp=fake", "/app/.auth/login/fake?redirectUri=%2Fapp%2F")]
    [DataRow("/app/account/login?idp=fake&returnUrl=%2Fapp%2Forders", "/app/.auth/login/fake?redirectUri=%2Fapp%2Forders")]
    [DataRow("/app/account/login?idp=fake&returnUrl=https%3A%2F%2Fother.example.test", "/app/.auth/login/fake?redirectUri=%2Fapp%2F")]
    public async Task TheLoginPageCanGoStraightToAProvider(string address, string expected)
    {
        await using var app = await SignInApp.StartAsync(new FakeProvider());

        Assert.AreEqual(expected, await app.LocationAfterAsync(HttpMethod.Get, address));
    }

    private sealed class FakeProvider() : DefaultAuthProvider("fake", HttpMethod.Post)
    {
        public OnAuthenticateResult Start { get; init; } = new() { Success = true };

        public OnCallBackResult Callback { get; init; } = new();

        public static FakeProvider For(string subject) => new()
        {
            Callback = new OnCallBackResult
            {
                Success = true,
                Principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", subject)], "fake")),
            },
        };

        public override Task<OnAuthenticateResult> OnAuthenticate(OnAuthenticateRequest authenticateRequest) => Task.FromResult(Start);

        public override Task<OnCallBackResult> OnCallback(OnCallbackRequest request) => Task.FromResult(Callback);
    }

    /// <summary>Keeps nothing, so every sign-in is unknown. Like the database, it takes no sign-in with a mail for nobody.</summary>
    private sealed class EmptyTicketStore : IEAVFrameworkTicketStore
    {
        public Task<TicketInformation> GetTicketInfoAsync(UnPersistTicketReuqest request) => Task.FromResult<TicketInformation>(null!);

        public Task PersistTicketAsync(PersistTicketRequest request) =>
            request.AuthProvider == "passwordless" && request.IdentityId is null
                ? throw new InvalidOperationException("A sign-in needs a user.")
                : Task.CompletedTask;
    }

    private sealed class SignInApp(IHost host) : IAsyncDisposable
    {
        private readonly CookieContainer cookies = new();
        private readonly HttpClient client = host.GetTestClient();

        public static async Task<SignInApp> StartAsync(IEasyAuthProvider provider)
        {
            var host = await new HostBuilder()
                .ConfigureWebHost(web => web
                    .UseTestServer(server => server.BaseAddress = new Uri("https://app.example.test"))
                    .ConfigureServices(services =>
                    {
                        services.AddRouting();
                        services.AddEAVFramework<DynamicContext>().AddAuthentication(options => options.FindIdentity = _ => Task.FromResult<Guid?>(null));
                        services.AddSingleton(provider);
                        services.AddSingleton<IEAVFrameworkTicketStore, EmptyTicketStore>();
                    })
                    .Configure(app => app
                        .UsePathBase("/app")
                        .UseRouting()
                        .UseEndpoints(endpoints => endpoints.AddEasyAuth())))
                .StartAsync();
            return new SignInApp(host);
        }

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string address)
        {
            var uri = new Uri(client.BaseAddress!, address);
            using var request = new HttpRequestMessage(method, uri);
            if (cookies.GetCookieHeader(uri) is { Length: > 0 } header)
                request.Headers.Add("Cookie", header);

            var response = await client.SendAsync(request);
            if (response.Headers.TryGetValues("Set-Cookie", out var values))
                foreach (var value in values)
                    cookies.SetCookies(uri, value);
            return response;
        }

        public async Task<string> LocationAfterAsync(HttpMethod method, string address)
        {
            using var response = await SendAsync(method, address);
            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
            return response.Headers.Location!.OriginalString;
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await host.StopAsync();
            host.Dispose();
        }
    }
}
