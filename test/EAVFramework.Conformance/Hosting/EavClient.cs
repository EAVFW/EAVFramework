using System.Net;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Hosting;

/// <summary>Calls the endpoints of the framework as one user.</summary>
public sealed class EavClient(HttpClient http, TestUser user)
{
    public Task<EavResponse> PostAsync(string collection, object record) =>
        SendAsync(HttpMethod.Post, $"{collection}/records", record);

    public Task<EavResponse> PatchAsync(string collection, Guid id, object changes) =>
        SendAsync(HttpMethod.Patch, $"{collection}/records/{id}", changes);

    public Task<EavResponse> DeleteAsync(string collection, Guid id) =>
        SendAsync(HttpMethod.Delete, $"{collection}/records/{id}");

    public Task<EavResponse> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    /// <summary>Creates a record that must be accepted and returns its id.</summary>
    public async Task<Guid> CreateAsync(string collection, object record)
    {
        var response = await PostAsync(collection, record);
        return (Guid)response.Require(HttpStatusCode.OK)["id"]!;
    }

    /// <summary>Changes a record; the change must be accepted.</summary>
    public async Task UpdateAsync(string collection, Guid id, object changes) =>
        (await PatchAsync(collection, id, changes)).Require(HttpStatusCode.OK);

    /// <summary>Reads one record that must exist.</summary>
    /// <param name="query">OData options such as <c>$expand=customer</c>.</param>
    public async Task<JObject> ReadAsync(string collection, Guid id, string query = "")
    {
        var response = await GetAsync($"{collection}/records/{id}?{query}");
        return (JObject)response.Require(HttpStatusCode.OK)["value"]!;
    }

    /// <summary>Reads the records that match an OData query.</summary>
    public async Task<EavPage> QueryAsync(string collection, string query = "")
    {
        var body = (await GetAsync($"{collection}?{query}")).Require(HttpStatusCode.OK);
        return new EavPage(((JArray)body["items"]!).Cast<JObject>().ToArray(), body.Value<long?>("count"));
    }

    private async Task<EavResponse> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/entities/{path}");
        request.Headers.Add(TestAuthenticationHandler.UserHeader, user.Id.ToString());
        request.Headers.Add(TestAuthenticationHandler.RolesHeader, string.Join(',', user.Roles));
        if (body is not null)
            request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request);
        return new EavResponse(response.StatusCode, await response.Content.ReadAsStringAsync());
    }
}
