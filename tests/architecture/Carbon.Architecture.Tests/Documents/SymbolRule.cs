// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A type or member a document names is declared; so is a packet or project a diagram names.</summary>
internal sealed partial class SymbolRule : IReferenceRule
{
    private readonly DeclaredNames _names;

    public SymbolRule(DeclaredNames names) => _names = names;

    public IEnumerable<Reference> References(LivingDocument document) => Named(document);

    /// <summary>The names of types, members and projects in <paramref name="document"/>.</summary>
    public static IEnumerable<Reference> Named(LivingDocument document)
    {
        foreach (CodeSpan span in document.Spans)
        {
            string name = Arguments().Replace(Generic().Replace(span.Text, string.Empty), string.Empty).TrimStart('@').TrimEnd(';');

            // Capitals alone are a variable or an abbreviation, and a file name is the business of the path rule.
            if (Symbol().IsMatch(name) && name.Any(char.IsLower) && !FileName().IsMatch(name))
            {
                yield return new Reference(span.Line, name);
            }
        }

        bool sequence = document.Mermaid.Any(static l => l.Text.Trim() == "sequenceDiagram");
        foreach (TextLine line in document.Mermaid)
        {
            foreach (Match project in Project().Matches(line.Text))
            {
                yield return new Reference(line.Line, project.Value);
            }

            Match message = sequence ? Message().Match(line.Text) : Match.Empty;
            if (message.Success)
            {
                foreach (Match word in Compound().Matches(message.Groups[1].Value))
                {
                    yield return new Reference(line.Line, word.Value);
                }
            }
        }
    }

    public string? Fault(LivingDocument document, Reference reference) => _names.Declares(reference.Name.Split('.'))
        ? null
        : $"'{reference.Name}' is declared in no source and no referenced assembly; name what the code has, or write plain text";

    [GeneratedRegex(@"<[^<>]*(<[^<>]*>)?[^<>]*>")]
    private static partial Regex Generic();

    [GeneratedRegex(@"\(.*\)")]
    private static partial Regex Arguments();

    [GeneratedRegex(@"^[A-Z][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")]
    private static partial Regex Symbol();

    [GeneratedRegex(@"\.(cs|csproj|slnx|sln|json|md|py|sh|ps1|yml|yaml|props|targets|ini|txt|png|jpg|ogg|wav|csv|db|log|exe|dll|so|dylib|zip|cpack|bmp|toml|xml|dmp|tsv)$")]
    private static partial Regex FileName();

    [GeneratedRegex(@"\bCarbon(\.[A-Z][A-Za-z0-9]*)+")]
    private static partial Regex Project();

    [GeneratedRegex(@"-[->)x]+[+\-]?\s*[^:]*:(.*)$")]
    private static partial Regex Message();

    // Two capitals apart, as every packet name has; a hyphenated or numbered word is a cipher or a port.
    [GeneratedRegex(@"(?<![\w.\-])[A-Z][a-z]+(?:[A-Z][a-z]*)+(?![\w\-])")]
    private static partial Regex Compound();
}
