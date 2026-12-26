#nullable enable

using Aspire.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Reads the file with the test users, and says what to correct when it is wrong.
    /// </summary>
    internal static class TestUserFile
    {
        private const string DefaultJobTitle = "Test user";

        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        public static IReadOnlyList<TestUser> Read(string path)
        {
            var users = ReadEntries(path).Select((entry, index) => ToUser(entry, index, path)).ToArray();

            var duplicate = users.GroupBy(user => user.Email, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
            if (duplicate is not null)
                throw Wrong(path, $"The email '{duplicate.Key}' is there {duplicate.Count()} times. Each user needs an email of their own.");

            return users;
        }

        private static Entry?[] ReadEntries(string path)
        {
            if (!File.Exists(path))
                throw new DistributedApplicationException(
                    $"The file with test users, '{path}', does not exist. Create it with the content [], or remove the call to ReadTestUsers().");

            try
            {
                return JsonSerializer.Deserialize<Entry?[]>(File.ReadAllText(path), Options) ?? [];
            }
            catch (JsonException exception)
            {
                throw Wrong(path, "It must be a list of users with the properties name, email, jobTitle and roles. " + exception.Message, exception);
            }
        }

        private static TestUser ToUser(Entry? entry, int index, string path)
        {
            var name = entry?.Name?.Trim();
            var email = entry?.Email?.Trim();

            if (string.IsNullOrEmpty(name))
                throw Wrong(path, $"User number {index + 1} has no name.");

            if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
                throw Wrong(path, $"The user '{name}' has no valid email.");

            if (entry!.Roles?.Any(string.IsNullOrWhiteSpace) == true)
                throw Wrong(path, $"The user '{name}' has a role without a name.");

            return new TestUser(name, email,
                string.IsNullOrWhiteSpace(entry.JobTitle) ? DefaultJobTitle : entry.JobTitle.Trim(),
                entry.Roles?.Select(role => role!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? []);
        }

        private static DistributedApplicationException Wrong(string path, string message, Exception? inner = null) =>
            new($"The file with test users, '{path}', is not right. {message}", inner);

        private sealed record Entry(string? Name, string? Email, string? JobTitle, string?[]? Roles);
    }
}
