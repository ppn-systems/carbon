// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A document in Vietnamese beside an English one has its headings and names what it names.</summary>
internal sealed class TranslationTwinRule
{
    private const string Vietnamese = ".vi.md";

    private readonly IReadOnlyList<IReferenceRule> _rules;

    public TranslationTwinRule(IReadOnlyList<IReferenceRule> rules) => _rules = rules;

    public IEnumerable<string> Faults(IReadOnlyList<LivingDocument> documents)
    {
        foreach (LivingDocument translation in documents.Where(static d => d.Path.EndsWith(Vietnamese, StringComparison.Ordinal)))
        {
            string original = translation.Path[..^Vietnamese.Length] + ".md";
            if (documents.FirstOrDefault(d => d.Path == original) is { } english)
            {
                foreach (string fault in this.Compare(english, translation))
                {
                    yield return fault;
                }
            }
        }
    }

    private IEnumerable<string> Compare(LivingDocument english, LivingDocument translation)
    {
        for (int i = 0; i < Math.Max(english.Headings.Count, translation.Headings.Count); i++)
        {
            if (i >= english.Headings.Count || i >= translation.Headings.Count || english.Headings[i].Level != translation.Headings[i].Level)
            {
                int line = i < translation.Headings.Count ? translation.Headings[i].Line : 1;
                yield return $"{translation.Path}:{line}: heading {i + 1} differs from {english.Path} in number or level; give both the same headings";
                break;
            }
        }

        Dictionary<string, int> left = this.Named(english);
        Dictionary<string, int> right = this.Named(translation);
        foreach ((string name, int line) in left.Where(n => !right.ContainsKey(n.Key)))
        {
            yield return $"{translation.Path}:1: does not name '{name}', which {english.Path}:{line} does; name it here too";
        }

        foreach ((string name, int line) in right.Where(n => !left.ContainsKey(n.Key)))
        {
            yield return $"{translation.Path}:{line}: names '{name}', which {english.Path} does not; name it in both or in neither";
        }
    }

    // What a document names, with a file and its twin in the other language counted as one.
    private Dictionary<string, int> Named(LivingDocument document)
    {
        Dictionary<string, int> named = new(StringComparer.Ordinal);
        foreach (IReferenceRule rule in _rules)
        {
            foreach (Reference reference in rule.References(document))
            {
                string name = reference.Name.Split('#')[0];
                if (name.Length > 0)
                {
                    named.TryAdd(
                        name.Replace(Vietnamese, ".md", StringComparison.Ordinal).Replace("-vi.png", "-en.png", StringComparison.Ordinal),
                        reference.Line);
                }
            }
        }

        return named;
    }
}
