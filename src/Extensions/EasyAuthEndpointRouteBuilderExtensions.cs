using System;
using System.Linq;
using System.Security.Claims;
using EAVFramework.Authentication;
using EAVFramework.Authentication.Passwordless;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System.Collections.Generic;
using EAVFramework.Configuration;
using System.Net;
using EAVFramework.OpenTelemetry;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Sprache;
using Microsoft.Extensions.Options;
using System.Net.Http;
using Microsoft.AspNetCore.Authentication.Cookies;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.IO;


namespace EAVFramework.Extensions
{


    public class OnAuthenticateRequest
    {
        public string CallbackUrl { get; set; }
        public HttpContext HttpContext { get; set; }
        public IServiceProvider ServiceProvider { get; set; }
        public Guid HandleId { get; set; }
        public Guid? IdentityId { get; set; }

        public Configuration.AuthenticationOptions Options { get; set; }
        public string Email { get; set; }
    }
    public class OnCallbackRequest
    {
        public HttpContext HttpContext { get; set; }
        public Configuration.AuthenticationOptions Options { get; set; }
        public Guid HandleId { get; set; }

        public string RedirectUri { get; set; }
        public Dictionary<string, StringValues> Ticket { get; set; }
        public Guid? IdentityId { get; set; }
        public Dictionary<string, StringValues> Props { get; set; }
    }


    public class LinkResult
    {
        public Guid HandleId { get; set; }
        public string Link { get; set; }
        public bool IsNew { get; set; }
    }

    public interface IPasswordLessLinkGenerator
    {
        Task<LinkResult> GenerateLink(Guid identityId, IDictionary<string, StringValues> state, string targetUrlOrPath, Guid handleId = default);
    }
    public class PasswordLessLinkGenerator<TContext, TSignin> : IPasswordLessLinkGenerator
          where TContext : DynamicContext
         where TSignin : DynamicEntity, ISigninRecord, new()

    {
        private readonly IOptions<EAVFrameworkOptions> _option;
        private readonly IEAVFrameworkTicketStore<TContext, TSignin> _ticketStore;
        private readonly IServiceProvider _serviceProvider;

        public PasswordLessLinkGenerator(IOptions<EAVFrameworkOptions> option,
            IEAVFrameworkTicketStore<TContext, TSignin> ticketStore,
            IServiceProvider serviceProvider)
        {
            _option = option;
            _ticketStore = ticketStore;
            _serviceProvider = serviceProvider;
        }
        public async Task<LinkResult> GenerateLink(Guid identityId, IDictionary<string, StringValues> state, string targetUrlOrPath, Guid handleId = default)
        {
            if (handleId != default)
            {
                var old = await _ticketStore.GetTicketInfoAsync(new UnPersistTicketReuqest
                {
                    HandleId = handleId,
                    ServiceProvider = _serviceProvider
                });

                if (old != null)
                {
                    return new LinkResult { Link = CreateCallabckUrl(handleId), HandleId = handleId, IsNew = false };
                }
            }


            if (handleId == default)
            {
                handleId = await _option.Value.Authentication.GenerateHandleId(_serviceProvider);
            }

            var ticket = CryptographyHelpers.Encrypt(handleId.ToString("N").Sha512(), handleId.ToString("N").Sha1(),
                           Encoding.UTF8.GetBytes(string.Join("&", state.SelectMany(k => k.Value.Select(v => $"{k.Key}={v}")))));


            await _ticketStore.PersistTicketAsync(new PersistTicketRequest
            {
                HandleId = handleId,
                //  HttpContext = httpcontext,
                IdentityId = identityId == default ? null : identityId,
                Ticket = ticket,
                RedirectUrl = targetUrlOrPath,
                ServiceProvider = _serviceProvider,
                AuthProvider = "passwordless",
                OwnerIdentity = _option.Value.SystemAdministratorIdentity
            });



            return new LinkResult { Link = CreateCallabckUrl(handleId), HandleId = handleId, IsNew = true };
        }

        private string CreateCallabckUrl(Guid handleId)
        {
            var baseUrl = _option.Value.Host?.TrimEnd('/');
            var callbackUrl = $"{baseUrl}{_option.Value.PathBase?.TrimEnd('/')}/.auth/login/passwordless/callback?token={handleId.ToString("N")}";
            return callbackUrl;
        }
    }

    /// <summary>
    /// Redirect URL is the url within the application that the user initiated signin from.
    /// Callback URL is the url that the external provider will redirect to after signin.
    /// </summary>

    public static class EasyAuthEndpointRouteBuilderExtensions
    {
        public static IEndpointRouteBuilder AddEasyAuth(
            this IEndpointRouteBuilder endpoints,
            AuthenticationProperties authenticationProperties = null)

        {
            var authProps = authenticationProperties ?? new AuthenticationProperties();
            return MapAuthEndpoints(endpoints, authProps);
        }

        private static IEndpointRouteBuilder MapAuthEndpoints(
            IEndpointRouteBuilder endpoints,
            AuthenticationProperties authProps)

        {
            var sp = endpoints.ServiceProvider;
            var metrics = sp.GetService<EAVMetrics>();
            var options = endpoints.ServiceProvider.GetService<EAVFrameworkOptions>();
            using var scope = sp.CreateScope();
            var authProviders = scope.ServiceProvider.GetServices<IEasyAuthProvider>().ToList();
            var loggerFactory = sp.GetService<ILoggerFactory>();

            foreach (var auth in authProviders.Where(x => x.AutoGenerateRoutes))
            {
                //https://docs.microsoft.com/en-us/azure/app-service/overview-authentication-authorization
                var authUrl = $"/.auth/login/{auth.AuthenticationName}";

                endpoints.MapGet(authUrl, async (HttpContext httpcontext, [FromServices] IEAVFrameworkTicketStore ticketStore, [FromQuery] string redirectUri, [FromQuery] string email) =>
                {
                    var logger = loggerFactory.CreateLogger($"EAVFW.Auth.{auth.AuthenticationName}");

                    metrics?.StartSignup(auth.AuthenticationName);

                    var handleId = await options.Authentication.GenerateHandleId(httpcontext.RequestServices);
                    var identityId = await options.Authentication.FindIdentity(new UserDiscoveryRequest { Email = email, HttpContext = httpcontext, ServiceProvider = httpcontext.RequestServices });

                    // A provider that needs a user it knows refuses the others below, so there is nothing to keep for them.
                    var isKnownUser = identityId.HasValue && identityId.Value != default;
                    var isRefused = !isKnownUser && auth is DefaultAuthProvider { NeedsKnownUser: true };

                    if (auth.UseTicketStore && !isRefused)
                    {
                        var ticket = CryptographyHelpers.Encrypt(handleId.ToString("N").Sha512(), handleId.ToString("N").Sha1(),
                            Encoding.UTF8.GetBytes(httpcontext.Request.QueryString.Value?.TrimStart('?')));


                        await ticketStore.PersistTicketAsync(new PersistTicketRequest
                        {
                            HandleId = handleId,
                            HttpContext = httpcontext,
                            IdentityId = isKnownUser ? identityId : null,
                            Ticket = ticket,
                            RedirectUrl = redirectUri,
                            ServiceProvider = httpcontext.RequestServices,
                            AuthProvider = auth.AuthenticationName,
                            OwnerIdentity = options.SystemAdministratorIdentity
                        });
                    }


                    var baseUrl = $"{new Uri(httpcontext.Request.GetDisplayUrl()).GetLeftPart(UriPartial.Authority)}";
                    var callbackUrl = $"{baseUrl}{httpcontext.Request.PathBase}/.auth/login/{auth.AuthenticationName}/callback?token={handleId.ToString("N")}";

                    var result = await auth.OnAuthenticate(new OnAuthenticateRequest
                    {
                        Options = options.Authentication,
                        ServiceProvider = httpcontext.RequestServices,
                        HttpContext = httpcontext,
                        CallbackUrl = callbackUrl,
                        HandleId = handleId,
                        IdentityId = identityId,
                        Email = email,
                    });


                    if (!result.Success)
                    {
                        logger.LogWarning("Login Failed, {errorMessage}", result.ErrorMessage);
                        metrics?.SigninFailed(auth.AuthenticationName);

                        RedirectToLoginWithError(httpcontext, auth.AuthenticationName, result.ErrorCode, result.ErrorSubCode, result.ErrorMessage);
                    }

                    //  await requestDelegate(httpcontext);
                }).WithMetadata(new AllowAnonymousAttribute());

                endpoints.MapMethods(
                    $"{authUrl}/callback",
                    new[] { auth.CallbackHttpMethod.ToString().ToUpperInvariant() },
                    async (HttpContext httpcontext, [FromServices] IEAVFrameworkTicketStore ticketStore, [FromQuery] string error, [FromQuery] string error_message, [FromQuery] string error_subcode) =>
                    {

                        /**
                         * If there is an error on the querystring, the login page tells the user about it.
                         */
                        if (!string.IsNullOrEmpty(error))
                        {
                            metrics?.SigninFailed(auth.AuthenticationName);
                            RedirectToLoginWithError(httpcontext, auth.AuthenticationName, error, error_subcode, error_message);

                            return;
                        }

                        /**
                         * Create a callback request object to pass to the auth provider
                         * 
                         */
                        var request = new OnCallbackRequest
                        {
                            HttpContext = httpcontext,
                            Options = options.Authentication,
                            Props = new Dictionary<string, StringValues>(httpcontext.Request.Query, StringComparer.OrdinalIgnoreCase)
                        };
                        /**
                         * The authprovider will by default populate the handleid from the
                         * querystring passed as props in the request.
                         * 
                         * Providers can override this method to populate the handleid from alternative places.
                         */
                        await auth.PopulateCallbackRequest(request);


                        /**
                         * If the handleid is not set, we will not populate redirect, 
                         * identity from ticket store and go directly to the oncallback
                         * on the provider.
                         */
                        if (request.HandleId != default)
                        {
                            var ticketinfo = await ticketStore.GetTicketInfoAsync(new UnPersistTicketReuqest
                            {
                                HandleId = request.HandleId,
                                ServiceProvider = httpcontext.RequestServices,
                                HttpContext = httpcontext
                            });

                            if (ticketinfo == null)
                            {
                                metrics?.SigninFailed(auth.AuthenticationName);
                                RedirectToLoginWithError(httpcontext, auth.AuthenticationName, "invalid_request", "sign_in_not_found", "The sign-in was not found. Try again.");

                                return;
                            }

                            request.Ticket = QueryHelpers.ParseNullableQuery
                                 (Encoding.UTF8.GetString(CryptographyHelpers.Decrypt(request.HandleId.ToString("N").Sha512(), request.HandleId.ToString("N").Sha1(), ticketinfo.Ticket)))
                                 ?? new Dictionary<string, StringValues> { };
                            request.IdentityId = ticketinfo.IdentityId;
                            request.RedirectUri = ticketinfo.RedirectUrl;


                        }

                        var result = await auth.OnCallback(request);

                        /**
                         * If the auth provider returns an error, the login page tells the user about it.
                         */
                        if (!result.Success)
                        {
                            metrics?.SigninFailed(auth.AuthenticationName);
                            RedirectToLoginWithError(httpcontext, auth.AuthenticationName, result.ErrorCode, result.ErrorSubCode, result.ErrorMessage);

                            return;
                        }

                        /**
                         * 
                         * If the auth provider returns success, we will sign in the external auth cookie.
                         * this is the the state stored for the account callback endpoint to retrieve and finally 
                         * sign in the user properly.
                         */

                        await httpcontext.SignInAsync(Constants.ExternalCookieAuthenticationScheme,
                            result.Principal, new AuthenticationProperties(

                                new Dictionary<string, string>
                                {
                                    ["handleId"] = request.HandleId.ToString(),
                                    ["callbackUrl"] = request.RedirectUri,
                                    ["schema"] = auth.AuthenticationName
                                })
                            {
                                RedirectUri = request.RedirectUri
                            });

                        httpcontext.Response.Redirect($"{httpcontext.Request.PathBase}/account/login/callback?provider={auth.AuthenticationName}");




                    }).WithMetadata(new AllowAnonymousAttribute());
            }

            endpoints.MapGet(Constants.UIConstants.DefaultRoutePaths.Login,
                async r =>
                {
                    var hasReturnUrl = r.Request.Query.TryGetValue("returnUrl", out StringValues returnUrlHeaders);
                    var redirect = hasReturnUrl ? returnUrlHeaders.FirstOrDefault() : $"{r.Request.PathBase}/";
                    // store the redirect in a cookie
                    // r.Response.Cookies.Append(Constants.DefaultLoginRedirectCookie, redirect);

                    var hasIdp = r.Request.Query.TryGetValue("idp", out StringValues idp);
                    if (hasIdp)
                    {
                        // if idp query param given, pass on directly to idp
                        r.Response.Redirect(
                            $"{r.Request.PathBase}/.auth/login/{Uri.EscapeDataString(idp.ToString())}{QueryString.Create("redirectUri", IsLocalPath(redirect) ? redirect : $"{r.Request.PathBase}/")}");
                    }
                    else
                    {
                        var webRootPath = r.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootPath;
                        // otherwise, serve this:
                        await r.Response.SendFileAsync($"{webRootPath}/account/login/index.html");
                    }
                }).WithMetadata(new AllowAnonymousAttribute());

            //The idp must set the expected claims at least.
            //when signed in, check cookie for the redirect uri
            endpoints.MapGet(Constants.UIConstants.DefaultRoutePaths.LoginCallback,
                async (HttpContext httpcontext, [FromQuery] string error, [FromQuery] string provider, [FromQuery] string error_message, [FromQuery] string error_subcode) =>
            {
                //http://docs.identityserver.io/en/latest/topics/signin_external_providers.html

                if (!string.IsNullOrEmpty(error))
                {
                    metrics?.SigninFailed(provider);
                    RedirectToLoginWithError(httpcontext, provider, error, error_subcode, error_message);
                    return;
                }

                // Opening this address without a sign-in in progress, or a second time, gives no external user.
                var result = await httpcontext.AuthenticateAsync(Constants.ExternalCookieAuthenticationScheme);
                var externalUser = result?.Principal;
                if (result?.Succeeded != true || externalUser == null)
                {
                    metrics?.SigninFailed(provider);
                    RedirectToLoginWithError(httpcontext, provider, "invalid_request", "sign_in_not_found", "The sign-in was not found. Try again.");
                    return;
                }

                var handleId = string.Empty;
                if (result.Properties.Items.ContainsKey("handleId"))
                {
                    handleId = result.Properties.Items["handleId"];
                }



                if (result.Properties.Items.ContainsKey("schema"))
                {
                    provider = result.Properties.Items["schema"];
                }



                // retrieve claims of the external user
                var claims = externalUser.Claims.ToList();

                // try to determine the unique id of the external user - the most common claim type for that are the sub claim and the NameIdentifier
                // depending on the external provider, some other claim type might be used
                var userIdClaim = claims.FirstOrDefault(x => x.Type == "sub") ??
                                  claims.FirstOrDefault(x => x.Type == ClaimTypes.NameIdentifier) ??
                                  claims.FirstOrDefault(x => x.Type == ClaimTypes.Email);

                if (string.IsNullOrWhiteSpace(userIdClaim?.Value) || (Guid.TryParse(userIdClaim.Value, out var userId) && userId == Guid.Empty))
                {
                    await httpcontext.SignOutAsync(Constants.ExternalCookieAuthenticationScheme);
                    metrics?.SigninFailed(provider);
                    RedirectToLoginWithError(httpcontext, provider, "access_denied", "user_not_found", "User not found");
                    return;
                }

                var externalUserId = userIdClaim.Value;
                var externalProvider = userIdClaim.Issuer;

                await options.Authentication.PopulateAuthenticationClaimsAsync(httpcontext, externalUser, claims, provider, handleId);

                var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Constants.DefaultCookieAuthenticationScheme));
                await httpcontext.SignInAsync(Constants.DefaultCookieAuthenticationScheme, principal,
                    new AuthenticationProperties());

                await options.Authentication.OnAuthenticatedAsync(httpcontext, principal, claims, provider, handleId);

                await httpcontext.SignOutAsync(Constants.ExternalCookieAuthenticationScheme);

                metrics?.SigninSuccess(provider);

                if (!string.IsNullOrWhiteSpace(result.Properties.RedirectUri))
                {

                    httpcontext.Response.Redirect(result.Properties.RedirectUri);
                }
                else
                //TODO make better way to get that return url
                if (httpcontext.Request.Cookies.TryGetValue(Constants.DefaultLoginRedirectCookie,
                    out string redirectUri))
                {
                    httpcontext.Response.Cookies.Delete(Constants.DefaultLoginRedirectCookie);
                    httpcontext.Response.Redirect(redirectUri);
                }
                else
                {


                    var baseUrl =
                        $"{new Uri(httpcontext.Request.GetDisplayUrl()).GetLeftPart(UriPartial.Authority)}";
                    httpcontext.Response.Redirect($"{baseUrl}{httpcontext.Request.PathBase}");
                }
            }).WithMetadata(new AllowAnonymousAttribute());

            endpoints.MapGet("/.auth/me", async context =>
            {
                // for now just take first authenticator
                var auth = await context.AuthenticateAsync(Constants.DefaultCookieAuthenticationScheme);

                if (auth.Succeeded)
                {

                    await context.Response.WriteJsonAsync(auth.Principal.Claims.GroupBy(k => k.Type).ToDictionary(k => k.Key, v => v.Skip(1).Any() ? v.Select(c => c.Value).ToArray() : v.Select(c => c.Value).First() as object));

                }
                else
                {
                    context.Response.StatusCode = 401;
                    await context.Response.WriteJsonAsync(new { error = "Not Authenticated" });

                }
            }).WithMetadata(new AllowAnonymousAttribute());

            endpoints.MapGet("/.auth/logout", async httpcontext =>
            {
                await httpcontext.SignOutAsync(Constants.DefaultCookieAuthenticationScheme);

                var impersonator = await httpcontext.AuthenticateAsync(Constants.ImpersonatorCookieAuthenticationSchema);
                if (impersonator.Succeeded)
                {
                    await httpcontext.SignInAsync("eavfw",
                    new ClaimsPrincipal(new ClaimsIdentity(impersonator.Principal.Claims, Constants.DefaultCookieAuthenticationScheme)),
                    new AuthenticationProperties());

                    await httpcontext.SignOutAsync(Constants.ImpersonatorCookieAuthenticationSchema);
                }

                httpcontext.Response.Redirect(httpcontext.Request.Query["post_logout_redirect_uri"]);
            });

            endpoints.MapPost("/.auth/signin/impersonate", async ctx =>
            {
                var body = JToken.ReadFrom(new JsonTextReader(new StreamReader(ctx.Request.BodyReader.AsStream())));

                var old = await ctx.AuthenticateAsync("eavfw");



                await ctx.SignInAsync("eavfw.impersonator",
          new ClaimsPrincipal(new ClaimsIdentity(old.Principal.Claims, Constants.ImpersonatorCookieAuthenticationSchema)),
          new AuthenticationProperties());


                var claims = new List<Claim>() { new Claim("sub", body.SelectToken("$.id").ToObject<Guid>().ToString()) };

                var a = ctx.RequestServices.GetRequiredService<IOptions<EAVFrameworkOptions>>();
                var user = new ClaimsPrincipal(new ClaimsIdentity(claims, Constants.DefaultCookieAuthenticationScheme));
                await a.Value.Authentication.PopulateAuthenticationClaimsAsync(ctx, user, claims, "impersonate", Guid.NewGuid().ToString());

                await ctx.SignInAsync(Constants.DefaultCookieAuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity(claims, Constants.DefaultCookieAuthenticationScheme)),
                    new AuthenticationProperties());



            }).RequireAuthorization("ImpersonatedSigninPolicy");


            return endpoints;
        }

        /// <summary>
        /// Sends the user back to the login page, which reads provider, error, error_subcode and error_message
        /// from its address and tells what went wrong.
        /// </summary>
        private static void RedirectToLoginWithError(HttpContext httpcontext, string provider, string error, string subCode, string message)
        {
            var query = QueryString.Create(new Dictionary<string, string>
            {
                ["provider"] = provider,
                ["error"] = string.IsNullOrEmpty(error) ? "server_error" : error,
                ["error_subcode"] = subCode,
                ["error_message"] = message,
            }.Where(parameter => !string.IsNullOrEmpty(parameter.Value)));

            httpcontext.Response.Redirect($"{httpcontext.Request.PathBase}{Constants.UIConstants.DefaultRoutePaths.Login}{query}");
        }

        /// <summary>True for an address in this app: a path that no browser reads as another host.</summary>
        private static bool IsLocalPath(string address) =>
            address is ['/', ..] && address is not ['/', '/' or '\\', ..] && !address.Any(char.IsControl);
    }
}