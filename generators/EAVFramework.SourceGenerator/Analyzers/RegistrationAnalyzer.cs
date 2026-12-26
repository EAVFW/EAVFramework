using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace EAVFramework.Analyzers
{
    /// <summary>
    /// Looks at the project that puts the app together: whether every plugin of the app, and every workflow
    /// the manifest names, is registered in it.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class RegistrationAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Rules.PluginNeverRegistered, Rules.WorkflowNotRegistered);

        public override void Initialize(AnalysisContext context)
        {
            // Startup.g.cs has the call that looks for plugins, and a message about another project is shown at it.
            context.ConfigureGeneratedCodeAnalysis(
                GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var types = PluginTypes.Find(start.Compilation);
                if (types == null) return;
                var found = new Registrations();
                start.RegisterOperationAction(call => found.Add((IInvocationOperation)call.Operation), OperationKind.Invocation);
                start.RegisterCompilationEndAction(end =>
                {
                    if (found.App == null) return;
                    var assemblies = AppAssemblies.Find(end.Compilation);
                    CheckPlugins(end, types, found, assemblies);
                    CheckWorkflows(end, found);
                });
            });
        }

        private static void CheckPlugins(CompilationAnalysisContext context, PluginTypes types, Registrations found, List<IAssemblySymbol> assemblies)
        {
            foreach (var assembly in assemblies)
            {
                foreach (var type in GetTypes(assembly.GlobalNamespace))
                {
                    if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsGenericType || !types.IsPlugin(type)) continue;
                    if (found.PluginsWithEvents.ContainsKey(type)) continue;
                    var hasAttribute = types.GetRegistrations(type).Count > 0;
                    if (hasAttribute && (found.Searched.ContainsKey(assembly) || found.Plugins.ContainsKey(type))) continue;
                    // A method such as AddCrmPlugins can do it, and what is in it cannot be read from here.
                    if (assemblies.Any(one => CanRegister(one, assembly, context.Compilation))) continue;
                    var isHere = type.Locations.FirstOrDefault(one => one.IsInSource);
                    context.ReportDiagnostic(Diagnostic.Create(Rules.PluginNeverRegistered, isHere ?? found.App,
                        type.Name, Explain(hasAttribute, assembly), Advise(hasAttribute, type, assembly, found)));
                }
            }
        }

        private static string Explain(bool hasAttribute, IAssemblySymbol assembly) => hasAttribute
            ? $"it is in the project '{assembly.Name}', where nobody looks"
            : $"it has no [PluginRegistration] (project '{assembly.Name}')";

        private static string Advise(bool hasAttribute, INamedTypeSymbol type, IAssemblySymbol assembly, Registrations found)
        {
            const string attribute = "Add [PluginRegistration(...)] with execution, operation and mode";
            var search = $"call WithPluginsDiscovery with a type from '{assembly.Name}', e.g. .WithPluginsDiscovery<{type.Name}>()";
            if (hasAttribute) return char.ToUpperInvariant(search[0]) + search.Substring(1);
            return found.Searched.ContainsKey(assembly) ? attribute : $"{attribute}, and {search}";
        }

        private static bool CanRegister(IAssemblySymbol one, IAssemblySymbol plugins, Compilation compilation)
        {
            // Calls in the project itself have been seen.
            if (SymbolEqualityComparer.Default.Equals(one, compilation.Assembly)) return false;
            var isSame = SymbolEqualityComparer.Default.Equals(one, plugins);
            if (!isSame && !one.Modules.Any(module => module.ReferencedAssemblies.Contains(plugins.Identity))) return false;
            return GetTypes(one.GlobalNamespace).Where(type => type.IsStatic)
                .SelectMany(type => type.GetMembers().OfType<IMethodSymbol>())
                .Any(method => method.IsExtensionMethod && IsBuilder(method.Parameters[0].Type));
        }

        private static bool IsBuilder(ITypeSymbol type) => type.Name == "IEAVFrameworkBuilder" || type.Name == "IServiceCollection";

        private static void CheckWorkflows(CompilationAnalysisContext context, Registrations found)
        {
            var names = found.Workflows.Keys.Select(one => one.Name).Distinct().OrderBy(one => one).ToList();
            foreach (var file in context.Options.AdditionalFiles.Where(one => one.Path.EndsWith("manifest.g.json")))
            {
                foreach (var workflow in ManifestWorkflows.Read(file, context.CancellationToken))
                {
                    if (found.Workflows.Keys.Any(one => ManifestWorkflows.IsSame(one.Name, workflow.Name))) continue;
                    var type = FindWorkflow(context.Compilation, workflow.Name);
                    // A package can register its own, in a method that cannot be read from here.
                    if (type != null && CanRegister(type.ContainingAssembly, type.ContainingAssembly, context.Compilation)) continue;
                    var known = names.Count == 0 ? "" : $", or write one of: {string.Join(", ", names)}";
                    var advice = type != null
                        ? $"Add .AddWorkflow<{type.Name}>() in Startup.cs{known}"
                        : $"Make a class {workflow.Name} that implements IWorkflow, and add .AddWorkflow<{workflow.Name}>() in Startup.cs{known}";
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rules.WorkflowNotRegistered, workflow.Location, workflow.Path, workflow.Name, advice));
                }
            }
        }

        private static INamedTypeSymbol FindWorkflow(Compilation compilation, string name) =>
            compilation.SourceModule.ReferencedAssemblySymbols.Concat(new[] { compilation.Assembly })
                .Where(assembly => assembly.TypeNames.Any(one => ManifestWorkflows.IsSame(one, name)))
                .SelectMany(assembly => GetTypes(assembly.GlobalNamespace))
                .FirstOrDefault(type => ManifestWorkflows.IsSame(type.Name, name)
                    && type.AllInterfaces.Any(one => one.Name == "IWorkflow"));

        private static IEnumerable<INamedTypeSymbol> GetTypes(INamespaceSymbol space) =>
            space.GetNamespaceMembers().SelectMany(GetTypes)
                .Concat(space.GetTypeMembers().SelectMany(WithNested));

        private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type) =>
            new[] { type }.Concat(type.GetTypeMembers().SelectMany(WithNested));

        /// <summary>The calls in the project that register something.</summary>
        private sealed class Registrations
        {
            /// <summary>A call that only the project of the app has. Null in all others.</summary>
            public Location App;
            /// <summary>Where <c>WithPluginsDiscovery</c> looks for classes with the attribute.</summary>
            public readonly ConcurrentDictionary<IAssemblySymbol, bool> Searched = NewSet<IAssemblySymbol>();
            /// <summary>Those that are named, and run when their attribute says.</summary>
            public readonly ConcurrentDictionary<ITypeSymbol, bool> Plugins = NewSet<ITypeSymbol>();
            /// <summary>Those that are named together with when they run, so they need no attribute.</summary>
            public readonly ConcurrentDictionary<ITypeSymbol, bool> PluginsWithEvents = NewSet<ITypeSymbol>();
            public readonly ConcurrentDictionary<ITypeSymbol, bool> Workflows = NewSet<ITypeSymbol>();

            public void Add(IInvocationOperation call)
            {
                var given = call.TargetMethod.TypeArguments;
                switch (call.TargetMethod.Name)
                {
                    case "WithPluginsDiscovery" when given.Length == 1 && given[0].ContainingAssembly != null:
                        Searched[given[0].ContainingAssembly] = true;
                        App = call.Syntax.GetLocation();
                        break;
                    case "AddEAVFramework":
                        if (App == null) App = call.Syntax.GetLocation();
                        break;
                    case "AddPlugin" when given.Length == 3:
                        PluginsWithEvents[given[0]] = true;
                        break;
                    case "AddPlugin" when given.Length == 1:
                        Plugins[given[0]] = true;
                        break;
                    case "AddPlugin":
                    case "AddDynamicContextPlugin":
                        foreach (var type in call.Descendants().OfType<ITypeOfOperation>()) Plugins[type.TypeOperand] = true;
                        break;
                    case "AddWorkflow" when given.Length == 1:
                        Workflows[given[0]] = true;
                        break;
                }
            }

            private static ConcurrentDictionary<T, bool> NewSet<T>() where T : ISymbol =>
                new ConcurrentDictionary<T, bool>((IEqualityComparer<T>)(object)SymbolEqualityComparer.Default);
        }
    }
}
