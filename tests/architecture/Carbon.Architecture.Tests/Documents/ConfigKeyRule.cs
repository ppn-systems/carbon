// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A config key is written <c>file.json:key.path</c> and is in the shipped file.</summary>
internal sealed partial class ConfigKeyRule : IReferenceRule
{
    private readonly ConfigFiles _files;

    public ConfigKeyRule(ConfigFiles files) => _files = files;

    public IEnumerable<Reference> References(LivingDocument document)
    {
        foreach (CodeSpan span in document.Spans)
        {
            if (Key().IsMatch(span.Text) || Arrow().IsMatch(span.Text))
            {
                yield return new Reference(span.Line, span.Text);
            }
        }
    }

    public string? Fault(LivingDocument document, Reference reference)
    {
        Match arrow = Arrow().Match(reference.Name);
        if (arrow.Success)
        {
            return $"'{reference.Name}' is not the form of a key; write `{arrow.Groups[1].Value}:{arrow.Groups[2].Value}`";
        }

        Match key = Key().Match(reference.Name);
        string? path = _files.Find(key.Groups[1].Value);
        if (path is null)
        {
            return $"no shipped file is called '{key.Groups[1].Value}'; name a file of resources/config";
        }

        return _files.HasKey(path, key.Groups[2].Value) ? null : $"{path} has no key '{key.Groups[2].Value}'; write one it has";
    }

    [GeneratedRegex(@"^([A-Za-z0-9_./\-]+\.json):([A-Za-z0-9_.\[\]*<>\-]*[A-Za-z_\]*>][A-Za-z0-9_.\[\]*<>\-]*)$")]
    private static partial Regex Key();

    [GeneratedRegex(@"^([A-Za-z0-9_./\-]+\.json)\s*(?:→|->)\s*([A-Za-z0-9_.]+)$")]
    private static partial Regex Arrow();
}
