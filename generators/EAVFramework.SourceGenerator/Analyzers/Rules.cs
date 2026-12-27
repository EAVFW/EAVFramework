using Microsoft.CodeAnalysis;

// The rules follow the version of the package, so there is no list of releases beside them.
#pragma warning disable RS2008

namespace EAVFramework.Analyzers
{
    /// <summary>
    /// What the analyzers say. A message tells what is wrong, why it matters and what to write instead,
    /// so a person or a coding agent can go on from it. The compiler adds the file and the line.
    /// </summary>
    internal static class Rules
    {
        private const string Category = "EAVFramework";

        public static readonly DiagnosticDescriptor PluginNeverRegistered = new DiagnosticDescriptor(
            "EAVFW001", "A plugin is never registered",
            "{0}: this plugin never runs, because {1}. {2}.",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        public static readonly DiagnosticDescriptor PluginAttributeWithoutInterface = new DiagnosticDescriptor(
            "EAVFW002", "[PluginRegistration] on a class that is not a plugin",
            "{0}: the attribute [PluginRegistration] needs a class that implements IPlugin<DynamicContext, {{Entity}}>. The app does not start without it. Add the interface, or remove the attribute.",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor SaveResultIgnored = new DiagnosticDescriptor(
            "EAVFW003", "The result of a save is not used",
            "{0}: a save that is refused does not throw, so the code goes on as if it was saved. Keep the result, and look at result.Errors.",
            Category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor SaveInsidePlugin = new DiagnosticDescriptor(
            "EAVFW004", "A plugin saves by itself",
            "{0}: do not save in a plugin. The save that is under way takes your records along. Remove the call.",
            Category, DiagnosticSeverity.Info, isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor WorkflowNotRegistered = new DiagnosticDescriptor(
            "EAVFW005", "A workflow in the manifest is not registered",
            "{0}: no workflow with the name '{1}' is registered, so the server cannot start it. {2}.",
            Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);
    }
}
