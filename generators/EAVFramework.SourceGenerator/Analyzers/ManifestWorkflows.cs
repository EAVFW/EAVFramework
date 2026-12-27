using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace EAVFramework.Analyzers
{
    /// <summary>A workflow that the manifest names, and where it does it.</summary>
    internal sealed class ManifestWorkflow
    {
        public string Name;
        public string Path;
        public Location Location;
    }

    internal static class ManifestWorkflows
    {
        /// <summary>The server finds a workflow by the name of its class, whatever the case.</summary>
        public static bool IsSame(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Every <c>"workflow": "Name"</c>. Leaves out one that is written in the manifest, an id, and an
        /// expression, as none of them is the name of a class.
        /// </summary>
        public static IEnumerable<ManifestWorkflow> Read(AdditionalText file, CancellationToken cancellationToken)
        {
            var text = file.GetText(cancellationToken);
            var found = new List<ManifestWorkflow>();
            if (text == null) return found;
            using (var reader = new JsonTextReader(new StringReader(text.ToString())) { DateParseHandling = DateParseHandling.None })
            {
                try
                {
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.PropertyName || (string)reader.Value != "workflow") continue;
                        var line = reader.LineNumber - 1;
                        var path = reader.Path.Replace("['", "/").Replace("']", "").Replace('.', '/');
                        if (!reader.Read() || reader.TokenType != JsonToken.String) continue;
                        var name = (string)reader.Value;
                        if (!IsName(name)) continue;
                        var span = text.Lines[line].Span;
                        var place = Location.Create(file.Path, span, text.Lines.GetLinePositionSpan(span));
                        found.Add(new ManifestWorkflow { Name = name, Path = path, Location = place });
                    }
                }
                catch (JsonReaderException)
                {
                    // The build that makes the file says what is wrong with it.
                }
            }
            return found;
        }

        private static bool IsName(string text) =>
            text.Length > 0 && (char.IsLetter(text[0]) || text[0] == '_') && !Guid.TryParse(text, out _);
    }
}
