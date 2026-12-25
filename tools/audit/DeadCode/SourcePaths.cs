// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeadCode;

/// <summary>Where the sources of a repository are: which of them are generated, and how a row names a place.</summary>
internal sealed class SourcePaths(string root)
{
    public bool IsGenerated(string? path) =>
        string.IsNullOrEmpty(path) || !path.StartsWith(root, StringComparison.Ordinal) || path.Contains("/artifacts/", StringComparison.Ordinal)
        || path.Contains("/obj/", StringComparison.Ordinal) || path.EndsWith(".g.cs", StringComparison.Ordinal);

    /// <summary>Whether somebody wrote a declaration of <paramref name="symbol"/>.</summary>
    public bool IsDeclaredInSource(ISymbol symbol) => this.DeclarationOf(symbol) is not null;

    /// <summary><c>path:line</c> of the first declaration somebody wrote; empty without one.</summary>
    public string Locate(ISymbol symbol)
    {
        if (this.DeclarationOf(symbol) is not { } location)
        {
            return string.Empty;
        }

        FileLinePositionSpan span = location.GetLineSpan();
        return $"{this.Relative(span.Path)}:{span.StartLinePosition.Line + 1}";
    }

    public string Relative(string path) =>
        path.StartsWith(root, StringComparison.Ordinal) ? path[(root.Length + 1)..] : path;

    private Location? DeclarationOf(ISymbol symbol) =>
        symbol.Locations.FirstOrDefault(l => l.IsInSource && !this.IsGenerated(l.SourceTree?.FilePath));
}
