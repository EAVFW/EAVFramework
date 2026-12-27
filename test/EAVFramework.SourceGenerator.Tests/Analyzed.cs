extern alias analyzers;

using analyzers::EAVFramework.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;

namespace EAVFramework.SourceGenerator.Tests;

/// <summary>Compiles code against the framework, and gives what the analyzers say about it.</summary>
internal static class Analyzed
{
    private const string Usings = """
        using EAVFramework;
        using EAVFramework.Configuration;
        using EAVFramework.Endpoints;
        using EAVFramework.Extensions;
        using EAVFramework.Plugins;
        using Microsoft.Extensions.DependencyInjection;
        using System;
        using System.Security.Claims;
        using System.Threading.Tasks;

        """;

    private static readonly MetadataReference[] Framework =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => !Path.GetFileName(path).Contains("SourceGenerator"))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();

    public static CSharpCompilation Compile(string name, string code, params MetadataReference[] projects) =>
        CompileFile(name, name + ".cs", code, projects);

    public static CSharpCompilation CompileFile(string name, string file, string code, params MetadataReference[] projects)
    {
        var tree = CSharpSyntaxTree.ParseText(Usings + code, path: file);
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var compilation = CSharpCompilation.Create(name, [tree], [.. Framework, .. projects], options);
        var errors = compilation.GetDiagnostics().Where(one => one.Severity == DiagnosticSeverity.Error).ToList();
        Assert.AreEqual(0, errors.Count, string.Join('\n', errors));
        return compilation;
    }

    /// <summary>The way a build refers to another project: by a reference assembly in <c>obj</c>.</summary>
    public static MetadataReference Build(this CSharpCompilation project, string folder = "obj/Debug/net10.0/ref")
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("eavfw").FullName, folder, project.AssemblyName + ".dll");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var stream = File.Create(path))
        {
            var options = new Microsoft.CodeAnalysis.Emit.EmitOptions(metadataOnly: true, includePrivateMembers: false);
            Assert.IsTrue(project.Emit(stream, options: options).Success);
        }
        return MetadataReference.CreateFromFile(path);
    }

    public static async Task<Diagnostic[]> RunAsync(CSharpCompilation project, string? manifest = null)
    {
        ImmutableArray<AdditionalText> files = manifest == null ? [] : [new ManifestFile(manifest)];
        ImmutableArray<DiagnosticAnalyzer> analyzers = [new PluginAnalyzer(), new RegistrationAnalyzer()];
        var found = await project.WithAnalyzers(analyzers, new AnalyzerOptions(files)).GetAnalyzerDiagnosticsAsync();
        // AD0001 is an analyzer that throws.
        Assert.IsFalse(found.Any(one => one.Id == "AD0001"), string.Join('\n', found));
        return [.. found.OrderBy(one => one.Location.SourceSpan.Start)];
    }

    public static Task<Diagnostic[]> RunAsync(string code) => RunAsync(Compile("Crm.Portal", code));

    private sealed class ManifestFile(string json) : AdditionalText
    {
        public override string Path => "src/Crm.Models/obj/manifest.g.json";
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(json);
    }
}
