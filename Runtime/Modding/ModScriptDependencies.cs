using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ColorlessOdyssey.Modding
{
    /// <summary>
    /// Finds the sources a mod needs, by following the code from the classes its prefabs use.
    /// Classes only designated by a string (reflection) cannot be detected.
    /// </summary>
    public static class ModScriptDependencies
    {
        /// <summary>
        /// Returns the sources declaring the root classes and everything they use, directly or not, sorted by path.
        /// </summary>
        /// <param name="candidatePaths">C# files that can be part of the mod.</param>
        /// <param name="rootTypeNames">Full names (namespace included) of the classes used by the mod.</param>
        /// <param name="errors">Filled with the root classes that no candidate declares.</param>
        /// <param name="optionalTypeNames">Other classes to include if a candidate declares them, as they may come from the game.</param>
        public static List<string> Find(IReadOnlyList<string> candidatePaths, IEnumerable<string> rootTypeNames, List<string> errors,
            IEnumerable<string> optionalTypeNames = null)
        {
            var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = new List<SyntaxTree>(candidatePaths.Count);

            foreach (var path in candidatePaths)
            {
                trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(path), parseOptions, path));
            }

            // Compile errors of unrelated candidates do not matter: the symbols are still resolved
            var compilation = CSharpCompilation.Create("ModDependencies", trees, ModScriptCompiler.GetReferences());
            var found = new HashSet<SyntaxTree>();
            var pending = new Queue<SyntaxTree>();

            foreach (var typeName in rootTypeNames)
            {
                var type = compilation.Assembly.GetTypeByMetadataName(typeName);

                if (type == null)
                {
                    errors.Add($"No script of the mod declares the class '{typeName}' (the namespace must be included).");

                    continue;
                }

                AddDeclarations(type, found, pending);
            }

            foreach (var typeName in optionalTypeNames ?? Array.Empty<string>())
            {
                var type = compilation.Assembly.GetTypeByMetadataName(typeName);

                if (type != null)
                {
                    AddDeclarations(type, found, pending);
                }
            }

            while (pending.Count > 0)
            {
                var tree = pending.Dequeue();
                var model = compilation.GetSemanticModel(tree);

                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    var info = model.GetSymbolInfo(node);

                    AddSymbol(info.Symbol, found, pending);

                    foreach (var candidate in info.CandidateSymbols)
                    {
                        AddSymbol(candidate, found, pending);
                    }
                }
            }

            var paths = new List<string>(found.Count);

            foreach (var tree in found)
            {
                paths.Add(tree.FilePath);
            }

            paths.Sort(StringComparer.Ordinal);

            return paths;
        }

        private static void AddSymbol(ISymbol symbol, HashSet<SyntaxTree> found, Queue<SyntaxTree> pending)
        {
            switch (symbol)
            {
                case null:
                case INamespaceSymbol:
                    return;
                case IArrayTypeSymbol array:
                    AddSymbol(array.ElementType, found, pending);

                    return;
                case INamedTypeSymbol type:
                    AddDeclarations(type.OriginalDefinition, found, pending);

                    foreach (var argument in type.TypeArguments)
                    {
                        // A type parameter has no file of its own, and following it could loop
                        if (argument is not ITypeParameterSymbol)
                        {
                            AddSymbol(argument, found, pending);
                        }
                    }

                    return;
                case IMethodSymbol method:
                    // An extension method called on an instance is declared by its static form
                    AddDeclarations((method.ReducedFrom ?? method).OriginalDefinition, found, pending);
                    AddSymbol(method.ContainingType, found, pending);

                    foreach (var argument in method.TypeArguments)
                    {
                        if (argument is not ITypeParameterSymbol)
                        {
                            AddSymbol(argument, found, pending);
                        }
                    }

                    return;
                case IFieldSymbol:
                case IPropertySymbol:
                case IEventSymbol:
                    AddSymbol(symbol.ContainingType, found, pending);

                    return;
            }
        }

        /// <summary>Queues every file declaring the symbol (several for a partial class). Does nothing for the game types.</summary>
        private static void AddDeclarations(ISymbol symbol, HashSet<SyntaxTree> found, Queue<SyntaxTree> pending)
        {
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                if (found.Add(reference.SyntaxTree))
                {
                    pending.Enqueue(reference.SyntaxTree);
                }
            }
        }
    }
}
