using Microsoft.CodeAnalysis;
using System.Collections.Generic;

namespace EAVFramework.Analyzers
{
    /// <summary>The project itself and the projects it refers to, but not the packages.</summary>
    internal static class AppAssemblies
    {
        public static List<IAssemblySymbol> Find(Compilation compilation)
        {
            var assemblies = new List<IAssemblySymbol> { compilation.Assembly };
            foreach (var reference in compilation.References)
            {
                if (IsProject(reference) && compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)
                {
                    assemblies.Add(assembly);
                }
            }
            return assemblies;
        }

        /// <summary>
        /// An editor gives the project. A build gives the file it made: <c>obj/Debug/net10.0/ref/Crm.BusinessLogic.dll</c>,
        /// or the one in <c>bin</c> when the project makes no reference assembly.
        /// </summary>
        private static bool IsProject(MetadataReference reference)
        {
            if (reference is CompilationReference) return true;
            var path = (reference as PortableExecutableReference)?.FilePath?.Replace('\\', '/') ?? "";
            return path.Contains("/obj/") || path.Contains("/bin/");
        }
    }
}
