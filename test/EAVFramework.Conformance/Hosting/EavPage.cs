using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Hosting;

/// <summary>The records a query returned, and the total when the query asked for <c>$count=true</c>.</summary>
public sealed record EavPage(IReadOnlyList<JObject> Items, long? Count)
{
    /// <summary>The values of one attribute, in the order the server returned the records.</summary>
    public string?[] Values(string attribute) => Items.Select(item => item.Value<string>(attribute)).ToArray();

    /// <summary>The values joined with commas, for one-line assertions.</summary>
    public string List(string attribute) => string.Join(",", Values(attribute));
}
