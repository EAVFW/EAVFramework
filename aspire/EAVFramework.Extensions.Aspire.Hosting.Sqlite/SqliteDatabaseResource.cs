using Aspire.Hosting.ApplicationModel;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// A SQLite database file.
    /// </summary>
    public sealed class SqliteDatabaseResource(string name, string path) : Resource(name), IResourceWithConnectionString
    {
        /// <summary>The full path of the file.</summary>
        public string Path { get; } = path;

        public ReferenceExpression ConnectionStringExpression => ReferenceExpression.Create($"Data Source={Path}");
    }
}
