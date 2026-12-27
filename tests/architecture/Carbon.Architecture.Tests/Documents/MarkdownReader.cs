// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Reads Markdown into what the rules look at: code spans, links, headings and diagrams.</summary>
internal static partial class MarkdownReader
{
    /// <summary>Reads <paramref name="text"/> as the document at <paramref name="path"/>.</summary>
    public static LivingDocument Read(string path, string text)
    {
        List<CodeSpan> spans = [];
        List<DocumentLink> links = [];
        List<Heading> headings = [];
        List<TextLine> prose = [];
        List<TextLine> mermaid = [];
        Dictionary<string, int> anchors = new(StringComparer.Ordinal);
        string fence = string.Empty;
        bool diagram = false;
        int number = 0;

        foreach (string line in text.Split('\n'))
        {
            number++;
            Match opened = Fence().Match(line);
            if (opened.Success)
            {
                string mark = opened.Groups[1].Value;
                if (fence.Length == 0)
                {
                    fence = mark;
                    diagram = opened.Groups[2].Value.Trim() == "mermaid";
                    continue;
                }

                if (mark[0] == fence[0] && mark.Length >= fence.Length && opened.Groups[2].Value.Trim().Length == 0)
                {
                    fence = string.Empty;
                    continue;
                }
            }

            if (fence.Length > 0)
            {
                if (diagram)
                {
                    mermaid.Add(new TextLine(number, line));
                }

                continue;
            }

            prose.Add(new TextLine(number, line));
            foreach (Match span in Span().Matches(line))
            {
                spans.Add(new CodeSpan(number, span.Groups[2].Value.Trim()));
            }

            // A link written as code is an example, not a link.
            string outsideCode = Span().Replace(line, " ");
            foreach (Match link in Link().Matches(outsideCode))
            {
                links.Add(new DocumentLink(number, (link.Groups[1].Success ? link.Groups[1] : link.Groups[2]).Value));
            }

            Match heading = HeadingLine().Match(line);
            if (heading.Success)
            {
                string anchor = Anchor(heading.Groups[2].Value);
                int seen = anchors.GetValueOrDefault(anchor);
                anchors[anchor] = seen + 1;
                headings.Add(new Heading(number, heading.Groups[1].Length, seen == 0 ? anchor : $"{anchor}-{seen}"));
            }
        }

        return new LivingDocument(path, spans, links, headings, prose, mermaid);
    }

    // The anchor GitHub gives a heading: its visible text in lower case, spaces as hyphens, other signs dropped.
    private static string Anchor(string heading)
    {
        string visible = Markup().Replace(LinkText().Replace(heading.Trim(), "$1"), string.Empty);
        StringBuilder anchor = new(visible.Length);
        foreach (char c in visible)
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_')
            {
                anchor.Append(char.ToLowerInvariant(c));
            }
            else if (c == ' ')
            {
                anchor.Append('-');
            }
        }

        return anchor.ToString();
    }

    [GeneratedRegex(@"^\s*(`{3,}|~{3,})([^`]*)$")]
    private static partial Regex Fence();

    [GeneratedRegex(@"(`+)(.+?)(?<!`)\1(?!`)")]
    private static partial Regex Span();

    [GeneratedRegex("""\]\(\s*<?([^)\s>]+)>?(?:\s+"[^"]*")?\s*\)|\b(?:src|href|srcset)="([^"\s]+)""")]
    private static partial Regex Link();

    [GeneratedRegex(@"^(#{1,6})\s+(.*?)\s*#*\s*$")]
    private static partial Regex HeadingLine();

    [GeneratedRegex(@"!?\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex LinkText();

    [GeneratedRegex(@"<[^>]+>|\*")]
    private static partial Regex Markup();
}
