// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>
/// The <c>CARBON_*</c> names the tree reads or sets: in C# those inside a string literal, for a comment reads nothing;
/// in scripts and settings files any.
/// </summary>
internal static partial class VariablesInUse
{
    // Without DEBUG the parser would skip the code that reads the variables of Debug builds.
    private static readonly CSharpParseOptions s_options = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    public static IReadOnlySet<string> Read(TrackedTree tree) => tree.Files
        .Where(static f => f.EndsWith(".cs", StringComparison.Ordinal) || Script().IsMatch(f))
        .AsParallel()
        .SelectMany(f => In(f, tree.Text(f)))
        .ToHashSet(StringComparer.Ordinal);

    public static IEnumerable<string> Matches(string text) => Name().Matches(text).Select(static m => m.Value);

    private static IEnumerable<string> In(string file, string text)
    {
        if (!file.EndsWith(".cs", StringComparison.Ordinal))
        {
            return Matches(text);
        }

        return text.Contains("CARBON_", StringComparison.Ordinal)
            ? CSharpSyntaxTree.ParseText(text, s_options).GetRoot().DescendantTokens().Where(IsText).SelectMany(static t => Matches(t.ValueText))
            : [];
    }

    private static bool IsText(SyntaxToken token) => token.Kind()
        is SyntaxKind.StringLiteralToken
        or SyntaxKind.SingleLineRawStringLiteralToken
        or SyntaxKind.MultiLineRawStringLiteralToken
        or SyntaxKind.InterpolatedStringTextToken;

    [GeneratedRegex(@"\bCARBON_[A-Z0-9_]+")]
    private static partial Regex Name();

    [GeneratedRegex(@"\.(py|sh|ps1|yml|yaml|props|targets|json)$|(^|/)(Dockerfile[^/]*|\.env[^/]*)$")]
    private static partial Regex Script();
}
