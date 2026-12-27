using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Immutable;
using System.Linq;

namespace EAVFramework.Analyzers
{
    /// <summary>Looks at one class or one call at a time: how a plugin is declared, and how code saves.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class PluginAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
            Rules.PluginAttributeWithoutInterface, Rules.SaveResultIgnored, Rules.SaveInsidePlugin);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var types = PluginTypes.Find(start.Compilation);
                if (types == null) return;
                start.RegisterSymbolAction(symbol => CheckDeclaration(symbol, types), SymbolKind.NamedType);
                start.RegisterOperationAction(call => CheckSave(call, types), OperationKind.Invocation);
            });
        }

        private static void CheckDeclaration(SymbolAnalysisContext context, PluginTypes types)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            var registrations = types.GetRegistrations(type);
            if (registrations.Count == 0 || types.IsPlugin(type)) return;
            var place = registrations[0].ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(
                Rules.PluginAttributeWithoutInterface, place ?? type.Locations[0], type.Name));
        }

        private static void CheckSave(OperationAnalysisContext context, PluginTypes types)
        {
            var call = (IInvocationOperation)context.Operation;
            if (!call.TargetMethod.Name.StartsWith("SaveChanges") || !IsContext(call.TargetMethod.ContainingType)) return;

            var type = GetOutermostType(context.ContainingSymbol);
            if (type != null && RunsInsideASave(type, types) && !HasScopeOfItsOwn(call))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rules.SaveInsidePlugin, call.Syntax.GetLocation(), type.Name));
                return;
            }
            if (types.IsSaveResult(call.Type) && IsStatement(call))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rules.SaveResultIgnored, call.Syntax.GetLocation(), GetName(context.ContainingSymbol)));
            }
        }

        private static bool IsContext(INamedTypeSymbol type)
        {
            for (var one = type; one != null; one = one.BaseType)
            {
                if (one.Name == "DbContext" || one.Name == "EAVDBContext") return true;
            }
            return false;
        }

        private static bool RunsInsideASave(INamedTypeSymbol type, PluginTypes types) =>
            types.IsPlugin(type) && types.GetRegistrations(type).Any(one => !PluginTypes.IsAsync(one));

        /// <summary>A context from a scope the plugin makes is not the one that is saving.</summary>
        private static bool HasScopeOfItsOwn(IOperation call)
        {
            var root = call;
            while (root.Parent != null) root = root.Parent;
            return root.Descendants().OfType<IInvocationOperation>()
                .Any(one => one.TargetMethod.Name == "CreateScope" || one.TargetMethod.Name == "CreateAsyncScope");
        }

        /// <summary><c>_ = await …</c> is not one, so there is a way to say that it is meant.</summary>
        private static bool IsStatement(IInvocationOperation call)
        {
            IOperation outer = call;
            while (outer.Parent is IAwaitOperation || outer.Parent is IConversionOperation
                || (outer.Parent is IInvocationOperation next && next.TargetMethod.Name == "ConfigureAwait"))
            {
                outer = outer.Parent;
            }
            return outer.Parent is IExpressionStatementOperation;
        }

        private static INamedTypeSymbol GetOutermostType(ISymbol symbol)
        {
            var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            while (type?.ContainingType != null) type = type.ContainingType;
            return type;
        }

        private static string GetName(ISymbol symbol) =>
            symbol.ContainingType == null ? symbol.Name : $"{symbol.ContainingType.Name}.{symbol.Name}";
    }
}
