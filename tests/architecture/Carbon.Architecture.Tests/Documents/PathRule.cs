// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A path written from the root exists, and so does a C# file named by itself.</summary>
internal sealed partial class PathRule : IReferenceRule
{
    private readonly TrackedTree _tree;

    public PathRule(TrackedTree tree) => _tree = tree;

    public IEnumerable<Reference> References(LivingDocument document)
    {
        foreach (CodeSpan span in document.Spans)
        {
            string text = LineSuffix().Replace(span.Text, string.Empty);
            // A space makes a command or a sentence; an angle bracket or a variable marks what is not a path of this tree.
            if (text.IndexOfAny([' ', '<', '$', '…', ':', '=']) >= 0 || text.Contains("...", StringComparison.Ordinal))
            {
                continue;
            }

            int slash = text.IndexOf('/', StringComparison.Ordinal);
            if ((slash > 0 && _tree.IsTopFolder(text[..slash])) || FileName().IsMatch(text))
            {
                yield return new Reference(span.Line, text.TrimEnd('/'));
            }
        }
    }

    public string? Fault(LivingDocument document, Reference reference)
    {
        if (!reference.Name.Contains('/', StringComparison.Ordinal))
        {
            // Only a source file must exist under its bare name: other names may be generated or lie in a mod pack.
            return !reference.Name.EndsWith(".cs", StringComparison.Ordinal) || _tree.FileNames.Any(n => Matches(n, reference.Name))
                ? null
                : $"no source file is called '{reference.Name}'; name one that exists";
        }

        return Expand(reference.Name).All(this.Holds)
            ? null
            : $"the path '{reference.Name}' does not exist; write a tracked path, or <...> for what is not in the repository";
    }

    private bool Holds(string path) => path.Contains('*', StringComparison.Ordinal)
        ? _tree.Files.Any(f => Matches(f, path))
        : _tree.Exists(path);

    private static bool Matches(string name, string pattern) => pattern.Contains('*', StringComparison.Ordinal)
        ? Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", "[^/]*", StringComparison.Ordinal) + "(/|$)")
        : string.Equals(name, pattern, StringComparison.Ordinal);

    // "a/{x,y}.json" names two files.
    private static IEnumerable<string> Expand(string path)
    {
        Match braces = Braces().Match(path);
        return braces.Success
            ? braces.Groups[1].Value.Split(',').SelectMany(part => Expand(path[..braces.Index] + part + path[(braces.Index + braces.Length)..]))
            : [path.TrimEnd('/')];
    }

    [GeneratedRegex(@":\d+(-\d+)?$")]
    private static partial Regex LineSuffix();

    [GeneratedRegex(@"^[A-Za-z0-9_.\-*{},]*[A-Za-z0-9_}]\.(cs|csproj|slnx|json|md|py|sh|ps1|yml|props|ini|png|txt|csv)$")]
    private static partial Regex FileName();

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex Braces();
}
