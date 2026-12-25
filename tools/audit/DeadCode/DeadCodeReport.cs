// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DeadCode;

/// <summary>The TSV of the judged symbols that product code does not use, and the counts of its rows.</summary>
/// <param name="Tsv">A header and one row per finding.</param>
/// <param name="Counts">How many rows of each status, in a sentence.</param>
internal sealed record DeadCodeReport(string Tsv, string Counts)
{
    public static DeadCodeReport Write(SourcePaths paths, Candidates candidates, SymbolUses uses)
    {
        StringBuilder rows = new();
        _ = rows.AppendLine("status\tkind\taccess\tsymbol\tlocation\tproject");
        int dead = 0;
        int testOnly = 0;
        int generatedOnly = 0;
        foreach ((ISymbol symbol, string project) in candidates.Symbols.OrderBy(c => paths.Locate(c.Symbol), StringComparer.Ordinal))
        {
            Origins origins = uses.Of(symbol);
            string? status = origins switch
            {
                { Product: true } => null,
                { Test: true } => "test-only",
                { Generated: true } => "generated-only",
                _ => "unreferenced",
            };

            if (status is null)
            {
                continue;
            }

            _ = status switch
            {
                "unreferenced" => dead++,
                "test-only" => testOnly++,
                _ => generatedOnly++,
            };
            _ = rows.Append(status).Append('\t')
                .Append(Kind(symbol)).Append('\t')
                .Append(symbol.DeclaredAccessibility).Append('\t')
                .Append(symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)).Append('\t')
                .Append(paths.Locate(symbol)).Append('\t')
                .Append(project).AppendLine();
        }

        int unusedParameters = 0;
        foreach ((IMethodSymbol method, IParameterSymbol parameter) in candidates.Parameters(uses))
        {
            if (uses.Uses(parameter))
            {
                continue;
            }

            unusedParameters++;
            _ = rows.Append("unused-parameter\tparameter\t").Append(method.DeclaredAccessibility).Append('\t')
                .Append(method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)).Append(" :: ").Append(parameter.Name).Append('\t')
                .Append(paths.Locate(method)).Append('\t')
                .Append(method.ContainingAssembly.Name).AppendLine();
        }

        return new DeadCodeReport(rows.ToString(), $"unreferenced {dead}, test-only {testOnly}, generated-only {generatedOnly}, unused parameters {unusedParameters}");
    }

    private static string Kind(ISymbol symbol) => symbol switch
    {
        INamedTypeSymbol t => t.TypeKind.ToString().ToLowerInvariant(),
        IMethodSymbol => "method",
        IPropertySymbol => "property",
        IFieldSymbol f => f.IsConst ? "const" : "field",
        IEventSymbol => "event",
        _ => symbol.Kind.ToString().ToLowerInvariant(),
    };
}
