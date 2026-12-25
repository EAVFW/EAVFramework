using EAVFW.Extensions.Manifest.SDK;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Manifests;

/// <summary>Reads a manifest of the suite and enriches it, as the build of an app does.</summary>
public static class ManifestFile
{
    // The enricher writes its result to a fixed folder, so it runs for one manifest at a time.
    private static readonly SemaphoreSlim Enricher = new(1);

    public static Task<JToken> LoadAsync(string fileName) => EnrichAsync(JToken.Parse(ReadText(fileName)));

    /// <summary>The enriched form of a manifest, which itself stays as it is.</summary>
    public static async Task<JToken> EnrichAsync(JToken source)
    {
        var manifest = source.DeepClone();

        await using var services = new ServiceCollection()
            .AddLogging()
            .AddManifestSDK<SQLClientParameterGenerator>()
            .BuildServiceProvider();

        await Enricher.WaitAsync();
        try
        {
            using var enriched = await services.GetRequiredService<IManifestEnricher>()
                .LoadJsonDocumentAsync(manifest, "", NullLogger.Instance);
            return manifest;
        }
        finally
        {
            Enricher.Release();
        }
    }

    private static string ReadText(string fileName)
    {
        using var stream = typeof(ManifestFile).Assembly.GetManifestResourceStream(fileName)
            ?? throw new FileNotFoundException($"No manifest named {fileName}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
