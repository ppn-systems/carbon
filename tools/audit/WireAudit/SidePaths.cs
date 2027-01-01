// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace WireAudit;

/// <summary>The one rule that maps a repository-relative path to a side.</summary>
internal static class SidePaths
{
    public static Side Of(string path) =>
        path.StartsWith("server/", StringComparison.Ordinal) ? Side.Server
        : path.StartsWith("app/", StringComparison.Ordinal) || path.StartsWith("desktop/", StringComparison.Ordinal) || path.StartsWith("wasm/", StringComparison.Ordinal) || path.StartsWith("graphics/", StringComparison.Ordinal) ? Side.Client
        : Side.Shared;

    /// <summary>The side of the source that declares <paramref name="member"/>; shared for a library member.</summary>
    public static Side Of(ISymbol member)
    {
        Location? loc = member.Locations.FirstOrDefault(static l => l.IsInSource);
        return loc is null ? Side.Shared : Of(loc.SourceTree!.FilePath);
    }

    public static bool IsContracts(string path) => path.StartsWith("contracts/", StringComparison.Ordinal);
}
