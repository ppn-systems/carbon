// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Relative links and their anchors lead somewhere.</summary>
internal sealed class LinkRule : IReferenceRule
{
    private readonly TrackedTree _tree;

    public LinkRule(TrackedTree tree) => _tree = tree;

    public IEnumerable<Reference> References(LivingDocument document) => document.Links
        .Where(static l => !l.Target.Contains("://", StringComparison.Ordinal) && !l.Target.StartsWith("mailto:", StringComparison.Ordinal))
        .Select(static l => new Reference(l.Line, l.Target));

    public string? Fault(LivingDocument document, Reference reference)
    {
        int hash = reference.Name.IndexOf('#', StringComparison.Ordinal);
        string file = hash < 0 ? reference.Name : reference.Name[..hash];
        string? path = file.Length == 0 ? document.Path : TrackedTree.Resolve(document.Folder, Uri.UnescapeDataString(file));
        if (path is null || !_tree.Exists(path))
        {
            return $"the link '{reference.Name}' leads nowhere; link a tracked file";
        }

        if (hash < 0 || !path.EndsWith(".md", StringComparison.Ordinal))
        {
            return null;
        }

        string anchor = Uri.UnescapeDataString(reference.Name[(hash + 1)..]);
        IReadOnlyList<Heading> headings = MarkdownReader.Read(path, _tree.Text(path)).Headings;
        return headings.Any(h => h.Anchor == anchor)
            ? null
            : $"the anchor of '{reference.Name}' is no heading of {path}; write one of: {string.Join(", ", headings.Select(h => "#" + h.Anchor))}";
    }
}
