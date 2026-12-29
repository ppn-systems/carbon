// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-215: the feature areas of the application stop hanging on each other. An area is a namespace directly under
/// <c>Carbon.Application</c> or under <c>Carbon.Application.World</c>; two areas that name each other's types are a
/// pair, and the pairs listed in <c>AreaPairAllowlist.txt</c> only get fewer.
/// </summary>
public sealed class AreaDependencyTests
{
    private const string PairList = "tests/architecture/Carbon.Architecture.Tests/AreaPairAllowlist.txt";

    private static readonly Lazy<IReadOnlySet<(string From, string To)>> s_edges = new(() => Edges(ApplicationSources()));

    [Fact]
    public void Areas_DoNotStartToNameEachOther() =>
        Violations.ShouldBeEmpty(
            Pairs(s_edges.Value).Except(ListedPairs()),
            "a new pair of areas that name each other (ADR-215 D4): move the piece that stands in the wrong area, or put a narrow interface where its user stands");

    [Fact]
    public void PairList_NamesOnlyPairsThatStillNameEachOther() =>
        Violations.ShouldBeEmpty(ListedPairs().Except(Pairs(s_edges.Value)), $"a pair that is broken leaves {PairList}");

    [Fact]
    public void Rule_WhenTwoAreasNameEachOther_ReportsThePair() =>
        Assert.Equal(
            ["World.A <> World.B"],
            Pairs(Edges(
            [
                "namespace Carbon.Application.World.A; using Carbon.Application.World.B; class One { Two? Other; }",
                "namespace Carbon.Application.World.B; using Carbon.Application.World.A; class Two { One? Other; }",
            ])));

    [Fact]
    public void Rule_WhenAPropertyOnlyHasTheNameOfAType_ReportsNothing() =>
        Assert.Empty(Edges(
        [
            "namespace Carbon.Application.World.A; class One { }",
            "namespace Carbon.Application.World.B; class Two { int One { get; set; } int Get() => this.One; }",
        ]));

    private static List<string> ListedPairs() =>
        [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, PairList)).Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private static List<string> Pairs(IReadOnlySet<(string From, string To)> edges) =>
        [.. edges.Where(edge => string.CompareOrdinal(edge.From, edge.To) < 0 && edges.Contains((edge.To, edge.From)))
            .Select(edge => $"{edge.From} <> {edge.To}")
            .Order(StringComparer.Ordinal)];

    private static IEnumerable<string> ApplicationSources() =>
        RepositoryLayout.TrackedFiles("server/Carbon.Application")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
            .Select(file => Path.Combine(RepositoryLayout.Root, file))
            .Where(File.Exists)
            .Select(File.ReadAllText);

    // Which area names a type of which other one, as the compiler reads the names.
    private static HashSet<(string From, string To)> Edges(IEnumerable<string> sources)
    {
        List<SyntaxTree> trees = [.. sources.Select(source => CSharpSyntaxTree.ParseText(source))];
        string platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Areas",
            trees,
            platform.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path) != "Carbon.Application.dll")
                .Select(path => MetadataReference.CreateFromFile(path)));
        HashSet<string> declared = [.. trees.SelectMany(tree => tree.GetRoot().DescendantNodes())
            .Select(node => node switch
            {
                BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
                DelegateDeclarationSyntax handler => handler.Identifier.ValueText,
                _ => string.Empty,
            })];

        HashSet<(string From, string To)> edges = [];
        foreach (SyntaxTree tree in trees)
        {
            SemanticModel model = compilation.GetSemanticModel(tree);
            string from = Area(tree.GetRoot().DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString());
            foreach (SimpleNameSyntax name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (!declared.Contains(name.Identifier.ValueText))
                {
                    continue;
                }

                SymbolInfo info = model.GetSymbolInfo(name);
                ISymbol? symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
                {
                    symbol = constructor.ContainingType;
                }

                if (symbol is INamedTypeSymbol type && type.Locations.Any(location => location.IsInSource))
                {
                    string to = Area(type.ContainingNamespace.ToDisplayString());
                    if (from.Length > 0 && to.Length > 0 && from != to)
                    {
                        _ = edges.Add((from, to));
                    }
                }
            }
        }

        return edges;
    }

    // "Carbon.Application.World.Hosting.Composition" counts to "World.Hosting".
    private static string Area(string? space)
    {
        const string Root = "Carbon.Application.";
        if (space is null || !space.StartsWith(Root, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        string[] parts = space[Root.Length..].Split('.');
        return parts[0] == "World" && parts.Length > 1 ? $"World.{parts[1]}" : parts[0];
    }
}
