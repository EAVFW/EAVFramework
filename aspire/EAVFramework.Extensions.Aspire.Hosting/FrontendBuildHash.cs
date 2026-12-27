#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// Tells whether the frontend of an app must be built again: its source, the manifests of its models or the versions
    /// of its packages have changed.
    /// </summary>
    internal static class FrontendBuildHash
    {
        private const string PackageLock = "package-lock.json";

        /// <param name="projectDirectory">The project of the app, with the frontend in <c>src</c>.</param>
        /// <param name="modelDirectories">The projects of the models the frontend shows.</param>
        public static string Create(string projectDirectory, IEnumerable<string> modelDirectories)
        {
            var parts = modelDirectories
                .Select(directory => Path.Combine(directory, "obj", "manifest.g.json"))
                .Append(FindPackageLock(projectDirectory))
                .Where(File.Exists)
                .Select(file => Convert.ToHexString(MD5.HashData(File.ReadAllBytes(file!))))
                .Order(StringComparer.Ordinal)
                .Prepend(BuildEAVFWAppsLifecycleHook.CreateMd5ForFolder(Path.Combine(projectDirectory, "src")));

            return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts)))).ToLowerInvariant();
        }

        /// <summary>The packages belong to the app or to the workspace it is part of.</summary>
        private static string? FindPackageLock(string projectDirectory)
        {
            for (var directory = new DirectoryInfo(projectDirectory); directory != null; directory = directory.Parent)
            {
                var file = Path.Combine(directory.FullName, PackageLock);
                if (File.Exists(file))
                    return file;
            }

            return null;
        }
    }
}
