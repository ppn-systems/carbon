// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The ids of the central packages: a package without managed code is named by its id alone.</summary>
internal static partial class PackageIds
{
    public static IReadOnlySet<string> Read(TrackedTree tree) => tree.Files
        .Where(static f => f.EndsWith("Directory.Packages.props", StringComparison.Ordinal))
        .SelectMany(f => Package().Matches(tree.Text(f)).Select(static m => m.Groups[1].Value))
        .ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex("PackageVersion Include=\"([^\"]+)\"")]
    private static partial Regex Package();
}
