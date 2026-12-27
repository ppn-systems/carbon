// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A <c>CARBON_*</c> variable is one that a source or script reads or sets.</summary>
internal sealed partial class EnvironmentNameRule : IReferenceRule
{
    private readonly IReadOnlySet<string> _known;

    public EnvironmentNameRule(IReadOnlySet<string> known) => _known = known;

    /// <summary>Every name the sources and scripts of the tree hold.</summary>
    public static IReadOnlySet<string> NamesIn(TrackedTree tree) => tree.Files
        .Where(static f => Script().IsMatch(f))
        .SelectMany(f => Name().Matches(tree.Text(f)).Select(static m => m.Value))
        .ToHashSet();

    public IEnumerable<Reference> References(LivingDocument document) => document.Spans
        .SelectMany(static s => Name().Matches(s.Text).Select(m => new Reference(s.Line, m.Value)))
        // "CARBON_DEBUG_*" names a family.
        .Where(static r => !r.Name.EndsWith('_'));

    public string? Fault(LivingDocument document, Reference reference) => _known.Contains(reference.Name)
        ? null
        : $"'{reference.Name}' is in no source or script; write a variable that is read";

    [GeneratedRegex(@"\bCARBON_[A-Z0-9_]+")]
    private static partial Regex Name();

    [GeneratedRegex(@"\.(cs|py|sh|ps1|yml|yaml|props|targets|json)$|(^|/)(Dockerfile[^/]*|\.env[^/]*)$")]
    private static partial Regex Script();
}
