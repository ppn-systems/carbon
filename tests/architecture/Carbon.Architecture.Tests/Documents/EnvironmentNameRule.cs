// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A <c>CARBON_*</c> variable is one that code or a script reads or sets.</summary>
internal sealed class EnvironmentNameRule : IReferenceRule
{
    private readonly IReadOnlySet<string> _known;

    public EnvironmentNameRule(IReadOnlySet<string> known) => _known = known;

    public IEnumerable<Reference> References(LivingDocument document) => document.Spans
        .SelectMany(static s => VariablesInUse.Matches(s.Text).Select(name => new Reference(s.Line, name)))
        // "CARBON_DEBUG_*" names a family.
        .Where(static r => !r.Name.EndsWith('_'));

    public string? Fault(LivingDocument document, Reference reference) => _known.Contains(reference.Name)
        ? null
        : $"'{reference.Name}' is in no source or script; write a variable that is read";
}
