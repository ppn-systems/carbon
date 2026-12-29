// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeadCode;

/// <summary>Where the sources of a repository are: which of them are generated, and how a row names a place.</summary>
internal sealed class SourcePaths(string root)
{
    private static readonly StringComparison s_pathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _root = root.TrimEnd('/', '\\').Replace('\\', '/');

    public bool IsGenerated(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return true;
        }

        string normalized = path.Replace('\\', '/');
        return !normalized.StartsWith(_root + "/", s_pathComparison)
            || normalized.Contains("/artifacts/", StringComparison.Ordinal)
            || normalized.Contains("/obj/", StringComparison.Ordinal)
            || normalized.EndsWith(".g.cs", StringComparison.Ordinal);
    }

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

    public string Relative(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.StartsWith(_root + "/", s_pathComparison) ? normalized[(_root.Length + 1)..] : normalized;
    }

    private Location? DeclarationOf(ISymbol symbol) =>
        symbol.Locations.FirstOrDefault(l => l.IsInSource && !this.IsGenerated(l.SourceTree?.FilePath));
}
