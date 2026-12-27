// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Every picture of the screenshot folder is shown by a living document.</summary>
internal sealed class ShownPictureRule
{
    private const string Folder = "docs/screenshots/";

    private readonly TrackedTree _tree;

    public ShownPictureRule(TrackedTree tree) => _tree = tree;

    public IEnumerable<string> Faults(IReadOnlyList<LivingDocument> documents)
    {
        HashSet<string?> shown = [.. documents.SelectMany(static d => d.Links.Select(l => TrackedTree.Resolve(d.Folder, l.Target)))];
        return _tree.Files
            .Where(f => f.StartsWith(Folder, StringComparison.Ordinal) && !f.EndsWith(".md", StringComparison.Ordinal) && !shown.Contains(f))
            .Select(static f => $"{f}:1: no living document shows this picture; show it or delete it");
    }
}
