using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EAVFramework.Conformance.Hosting;

/// <summary>Signs in the user that <see cref="EavClient"/> names in the request headers.</summary>
public sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "Conformance";
    public const string UserHeader = "X-Conformance-User";
    public const string RolesHeader = "X-Conformance-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Guid.TryParse(Request.Headers[UserHeader], out var id) || id == Guid.Empty)
            return Task.FromResult(AuthenticateResult.NoResult());

        var user = new TestUser(id, Request.Headers[RolesHeader].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(user.ToPrincipal(), Scheme)));
    }
}
