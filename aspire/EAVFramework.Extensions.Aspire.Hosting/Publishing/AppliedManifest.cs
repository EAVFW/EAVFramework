#nullable enable

using Microsoft.Extensions.Logging;
using System;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// A copy of the complete manifest that the local database has its tables from. The tool <c>eavfw</c> compares the
    /// model with it. It is a help: without the copy the tool goes by Git and the kept versions.
    /// </summary>
    internal sealed class AppliedManifest
    {
        private readonly string _path;
        private readonly byte[] _content;

        private AppliedManifest(string path, byte[] content) => (_path, _content) = (path, content);

        /// <summary>Reads the manifest before the tables are changed, because somebody can make a new one meanwhile.</summary>
        public static AppliedManifest Read(string modelPath)
        {
            var folder = Path.Combine(Path.GetDirectoryName(modelPath)!, "obj");
            return new(Path.Combine(folder, "manifest.applied.g.json"), File.ReadAllBytes(Path.Combine(folder, "manifest.g.json")));
        }

        public void Keep(ILogger logger)
        {
            try
            {
                var unfinished = _path + ".tmp";
                File.WriteAllBytes(unfinished, _content);
                File.Move(unfinished, _path, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "The copy of the manifest that the database has could not be written to {Path}", _path);
            }
        }
    }
}
