// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace DeadCode;

/// <summary>
/// Compares symbols by assembly and documentation id. Each project has its own compilation, and the same source symbol
/// seen through a project reference is not always the same instance, so reference equality would miss
/// cross-project uses. The two parts of a partial member have one id, so a use of either is a use of both.
/// </summary>
internal sealed class SymbolKeyComparer : IEqualityComparer<ISymbol>
{
    public static readonly SymbolKeyComparer Instance = new();

    public bool Equals(ISymbol? x, ISymbol? y) => x is not null && y is not null && string.Equals(Key(x), Key(y), StringComparison.Ordinal);

    public int GetHashCode(ISymbol obj) => StringComparer.Ordinal.GetHashCode(Key(obj));

    private static string Key(ISymbol symbol) => symbol switch
    {
        IParameterSymbol { ContainingSymbol: { } owner } p => Key(owner) + "#" + p.Ordinal.ToString(CultureInfo.InvariantCulture),
        _ => (symbol.ContainingAssembly?.Name ?? string.Empty) + "|" + (symbol.OriginalDefinition.GetDocumentationCommentId() ?? symbol.ToDisplayString()),
    };
}
