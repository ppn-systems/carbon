// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A comment, message or script that names a document names one that exists.</summary>
internal sealed partial class SourceDocumentPathRule
{
    private readonly TrackedTree _tree;

    public SourceDocumentPathRule(TrackedTree tree) => _tree = tree;

    public IEnumerable<string> Faults() => _tree.Files
        .Where(static f => Source().IsMatch(f))
        .SelectMany(this.FaultsOf);

    private IEnumerable<string> FaultsOf(string file)
    {
        string text = _tree.Text(file);
        foreach (Match found in DocumentPath().Matches(text))
        {
            string path = found.Value.TrimEnd('.', '/', '-');

            // A pattern or a name still to be filled in is not a path.
            if (path.IndexOfAny(['*', '<', '{', '$']) < 0 && !_tree.Exists(path))
            {
                yield return $"{file}:{text.AsSpan(0, found.Index).Count('\n') + 1}: '{path}' does not exist; write the path the document has now";
            }
        }
    }

    [GeneratedRegex(@"\.(cs|py|sh|yml|ini|txt)$")]
    private static partial Regex Source();

    // "<N>" is part of a path still to be filled in; the "</c>" that closes a code word in a comment is not.
    [GeneratedRegex(@"(?<![\w./\-])docs/(?:[\w\-./*{}$]|<(?!/)[^<>\s]*>)+")]
    private static partial Regex DocumentPath();
}
