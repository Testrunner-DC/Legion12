// Read-only semantic inventory. Only the SDK regex generator runs. No server code or project analyzers are executed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace L12.Tools;

public static class TypeDependencies
{
    static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat;
    static readonly CSharpParseOptions Options = new CSharpParseOptions(LanguageVersion.Latest,
        preprocessorSymbols: new[] { "TRACE", "RELEASE", "NET", "NET10_0", "NET10_0_OR_GREATER", "NETCOREAPP" });

    static SortedDictionary<string, SortedSet<string>> Analyze(IEnumerable<SyntaxTree> trees,
        MetadataReference[] references, OutputKind kind, ISourceGenerator generator = null)
    {
        var compilation = CSharpCompilation.Create("GrandUMIServer", trees, references,
            new CSharpCompilationOptions(kind, nullableContextOptions: NullableContextOptions.Enable));
        if (generator != null)
        {
            CSharpGeneratorDriver.Create(new[] { generator }, parseOptions: Options)
                .RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics);
            if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
                throw new InvalidOperationException(string.Join("\n", diagnostics));
            compilation = (CSharpCompilation)updated;
        }
        var errors = compilation.GetDiagnostics().Where(e => e.Severity == DiagnosticSeverity.Error).Take(6).ToList();
        if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.ToString())));
        var result = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();
            foreach (var declaration in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                if (declaration is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)) continue;
                if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol owner) continue;
                string name = owner.OriginalDefinition.ToDisplayString(Format);
                if (!result.TryGetValue(name, out var targets))
                    result.Add(name, targets = new SortedSet<string>(StringComparer.Ordinal));

                var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
                void Add(ITypeSymbol type)
                {
                    if (type == null || !seen.Add(type)) return;
                    if (type is IArrayTypeSymbol array) { Add(array.ElementType); return; }
                    if (type is not INamedTypeSymbol named || named.IsAnonymousType) return;
                    // An inferred Task<IReadOnlyList<Row>> has no Row syntax at the
                    // call site. Inspect its arguments even when the wrapper is external.
                    foreach (var argument in named.TypeArguments) Add(argument);
                    var target = named.OriginalDefinition;
                    if (!SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, compilation.Assembly)) return;
                    string id = target.ToDisplayString(Format);
                    if (id != name) targets.Add(id);
                }

                // Nested declarations have their own owner. Include method bodies,
                // base lists, generic arguments, alias targets and member owners.
                foreach (var node in declaration.DescendantNodes(n => n == declaration ||
                    n is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)))
                {
                    if (node is not (SimpleNameSyntax or ImplicitObjectCreationExpressionSyntax)) continue;
                    var symbol = model.GetSymbolInfo(node).Symbol;
                    if (symbol is IAliasSymbol alias) symbol = alias.Target;
                    switch (symbol)
                    {
                        case INamedTypeSymbol type: Add(type); break;
                        case IMethodSymbol m: Add((m.ReducedFrom ?? m).ContainingType); Add(m.ReturnType); break;
                        case IPropertySymbol p: Add(p.ContainingType); Add(p.Type); break;
                        case IFieldSymbol f: Add(f.ContainingType); Add(f.Type); break;
                        case IEventSymbol e: Add(e.ContainingType); Add(e.Type); break;
                        case ILocalSymbol local: Add(local.Type); break;
                        case IParameterSymbol arg: Add(arg.Type); break;
                    }
                }
            }
        }
        return result;
    }

    public static object Scan(string[] sources, string[] assemblies, string sdkRegexGenerator)
    {
        var references = assemblies.Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        SyntaxTree Parse(string source) => CSharpSyntaxTree.ParseText(source, Options);
        var probe = Analyze(new[] {
            Parse("namespace A { class Row {} static class Provider { public static System.Collections.Generic.IReadOnlyList<Row[]> Rows() => null; } class Inferred { public int Count() { var rows = Provider.Rows(); return rows.Count; } } }"),
            Parse("using Alias = B.T; namespace A { class T {} class NestedOnly {} partial class Owner { Alias[] Items; class Nested { NestedOnly Local; } } }"),
            Parse("namespace B { public class T {} } namespace A { partial class Owner { System.Collections.Generic.List<T> More; public void Run() { Helper.Go(); } } static class Helper { public static void Go() {} } }")
        }, references, OutputKind.DynamicallyLinkedLibrary);
        if (!probe["global::A.Inferred"].SetEquals(new[] {"global::A.Provider","global::A.Row"}) ||
            !probe["global::A.Owner"].SetEquals(new[] {"global::A.Helper","global::A.T","global::B.T"}) ||
            !probe["global::A.Owner.Nested"].SetEquals(new[] {"global::A.NestedOnly"}) || probe["global::B.T"].Count != 0)
            throw new InvalidOperationException("Type dependency self-check failed");

        var generatorType = System.Reflection.Assembly.LoadFrom(sdkRegexGenerator).GetType(
            "System.Text.RegularExpressions.Generator.RegexGenerator", throwOnError: true);
        var generator = ((IIncrementalGenerator)Activator.CreateInstance(generatorType)).AsSourceGenerator();
        var graph = Analyze(sources.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), Options, file)).ToArray(),
            references, OutputKind.ConsoleApplication, generator);
        if (graph.Values.SelectMany(x => x).Any(id => !graph.ContainsKey(id)))
            throw new InvalidOperationException("Referenced declaration missing from type inventory");
        return new { files = sources.Length, types = graph.Count, references = graph.Values.Sum(set => set.Count),
            selfCheck = true, dependencies = graph };
    }
}
