using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;

namespace EAVFramework.Analyzers
{
    /// <summary>The types of the framework that the analyzers look for, and questions about them.</summary>
    internal sealed class PluginTypes
    {
        private const int AsyncMode = 1;

        private readonly INamedTypeSymbol _plugin;
        private readonly INamedTypeSymbol _registration;
        private readonly INamedTypeSymbol _operationContext;

        private PluginTypes(INamedTypeSymbol plugin, INamedTypeSymbol registration, INamedTypeSymbol operationContext)
        {
            _plugin = plugin;
            _registration = registration;
            _operationContext = operationContext;
        }

        /// <summary>Null in a project that does not use the framework.</summary>
        public static PluginTypes Find(Compilation compilation)
        {
            var plugin = compilation.GetTypeByMetadataName("EAVFramework.Plugins.IPlugin`2");
            var registration = compilation.GetTypeByMetadataName("EAVFramework.Plugins.PluginRegistrationAttribute");
            if (plugin == null || registration == null) return null;
            return new PluginTypes(plugin, registration, compilation.GetTypeByMetadataName("EAVFramework.Endpoints.OperationContext`1"));
        }

        public bool IsPlugin(INamedTypeSymbol type) =>
            type.AllInterfaces.Any(one => Same(one.OriginalDefinition, _plugin));

        public List<AttributeData> GetRegistrations(INamedTypeSymbol type) =>
            type.GetAttributes().Where(one => Same(one.AttributeClass, _registration)).ToList();

        /// <summary>Such a plugin runs by itself after the save, so it has to save what it changes.</summary>
        public static bool IsAsync(AttributeData registration) =>
            registration.ConstructorArguments.Length == 4
            && registration.ConstructorArguments[3].Value is int mode && mode == AsyncMode;

        /// <summary><c>ValueTask&lt;OperationContext&lt;T&gt;&gt;</c>, or the same without the task.</summary>
        public bool IsSaveResult(ITypeSymbol type)
        {
            if (_operationContext == null || !(type is INamedTypeSymbol named)) return false;
            if (Same(named.OriginalDefinition, _operationContext)) return true;
            return named.TypeArguments.Length == 1 && named.Name.EndsWith("Task")
                && Same(named.TypeArguments[0].OriginalDefinition, _operationContext);
        }

        private static bool Same(ISymbol a, ISymbol b) => SymbolEqualityComparer.Default.Equals(a, b);
    }
}
