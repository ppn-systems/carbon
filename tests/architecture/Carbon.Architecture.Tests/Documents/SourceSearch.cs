// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>
/// Reads the declarations of the few sources that can matter: those that mention a name of a document which no assembly
/// declares, as a test or a tool does, and then those of the base types found there.
/// </summary>
internal sealed class SourceSearch
{
    private readonly TrackedTree _tree;
    private readonly DeclaredNames _assemblies;

    public SourceSearch(TrackedTree tree, DeclaredNames assemblies)
    {
        _tree = tree;
        _assemblies = assemblies;
    }

    public TypeCatalog Read(IEnumerable<LivingDocument> documents)
    {
        TypeCatalog catalog = new();
        List<string> unread = [.. _tree.Files.Where(static f => f.EndsWith(".cs", StringComparison.Ordinal))];
        HashSet<string> searched = new(StringComparer.Ordinal);
        HashSet<string> wanted = this.Wanted(documents);
        while (wanted.Count > 0)
        {
            searched.UnionWith(wanted);
            SearchValues<string> words = SearchValues.Create([.. wanted], StringComparison.Ordinal);
            HashSet<string> found = [.. unread.AsParallel().Where(f => _tree.Text(f).AsSpan().ContainsAny(words))];
            unread.RemoveAll(found.Contains);
            catalog.Add(SourceDeclarations.Read(found.Select(_tree.Text)));
            wanted = [.. catalog.AllBases.Where(b => !searched.Contains(b) && !_assemblies.Declares([b]))];
        }

        return catalog;
    }

    private HashSet<string> Wanted(IEnumerable<LivingDocument> documents)
    {
        HashSet<string> wanted = new(StringComparer.Ordinal);
        foreach (string[] parts in documents.SelectMany(SymbolRule.Named).Select(static r => r.Name.Split('.')))
        {
            if (_assemblies.Declares(parts))
            {
                continue;
            }

            List<string> unknown = [.. parts.Where(p => !_assemblies.Declares([p]))];

            // All of them known on their own: the type after the namespace may still be one of a source.
            wanted.UnionWith(unknown.Count > 0 ? unknown : parts.SkipWhile(static p => p == "Carbon").Take(1));
        }

        return wanted;
    }
}
