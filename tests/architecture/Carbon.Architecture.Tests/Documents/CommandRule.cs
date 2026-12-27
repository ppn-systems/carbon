// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A <c>/command</c> is one that is registered. A folder is written with a second slash.</summary>
internal sealed partial class CommandRule : IReferenceRule
{
    private readonly IReadOnlySet<string> _verbs;

    public CommandRule(IReadOnlySet<string> verbs) => _verbs = verbs;

    public IEnumerable<Reference> References(LivingDocument document)
    {
        foreach (CodeSpan span in document.Spans)
        {
            Match command = Command().Match(span.Text);
            if (command.Success)
            {
                yield return new Reference(span.Line, "/" + command.Groups[1].Value);
            }
        }
    }

    public string? Fault(LivingDocument document, Reference reference) => _verbs.Contains(reference.Name[1..])
        ? null
        : $"'{reference.Name}' is no registered command; write one that is, or end a folder with a slash";

    [GeneratedRegex(@"^/([a-z?][a-z_\-]*)(\s|$)")]
    private static partial Regex Command();
}
