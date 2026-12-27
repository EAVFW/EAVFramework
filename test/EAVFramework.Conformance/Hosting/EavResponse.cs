using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Hosting;

/// <summary>The answer to a request, with dates kept as the text the server wrote.</summary>
public sealed record EavResponse(HttpStatusCode Status, string Body)
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        DateParseHandling = DateParseHandling.None,
        FloatParseHandling = FloatParseHandling.Decimal
    };

    public JObject Json => JsonConvert.DeserializeObject<JObject>(Body, Settings) ?? [];

    /// <summary>The codes of the errors in the answer, in alphabetical order.</summary>
    public string[] ErrorCodes => Json["errors"] is JArray errors
        ? errors.Select(error => ((JObject)error).GetValue("code", StringComparison.OrdinalIgnoreCase)?.ToString() ?? "").Order().ToArray()
        : [];

    public JObject Require(HttpStatusCode expected)
    {
        Assert.AreEqual(expected, Status, Body);
        return Json;
    }
}
