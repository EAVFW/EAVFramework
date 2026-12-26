using System;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    /// <summary>A folder next to the tests, removed when the test is done.</summary>
    internal sealed class TestFolder : IDisposable
    {
        public string FullName { get; } =
            Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "folders", Guid.NewGuid().ToString("N"))).FullName;

        public string Write(string name, string content)
        {
            var path = Path.Combine(FullName, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(FullName, recursive: true);
    }
}
