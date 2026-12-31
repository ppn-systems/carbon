// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>
/// One line of a player's file, understood on its own: no line can take another with it, also one that ends in a
/// backslash or looks like a section header.
/// </summary>
/// <param name="Number">The 1-based line number.</param>
/// <param name="Text">The line as it stands in the file.</param>
/// <param name="Key">The full key of a <c>key = value</c> line, else <see langword="null"/>.</param>
/// <param name="Value">The unescaped value of such a line.</param>
/// <param name="IsBroken">Whether the line is neither a fact, a comment nor blank.</param>
internal readonly record struct PlayerLine(int Number, string Text, string? Key, string Value, bool IsBroken)
{
    /// <summary>The lines of <paramref name="content"/>.</summary>
    public static List<PlayerLine> ReadAll(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(Encoding.UTF8.Preamble))
        {
            content = content[Encoding.UTF8.Preamble.Length..];
        }

        List<PlayerLine> lines = [];
        while (!content.IsEmpty)
        {
            int end = content.IndexOf((byte)'\n');
            ReadOnlySpan<byte> line = end < 0 ? content : content[..end];
            content = end < 0 ? [] : content[(end + 1)..];
            lines.Add(Parse(line.TrimEnd((byte)'\r'), lines.Count + 1));
        }

        return lines;
    }

    private static PlayerLine Parse(ReadOnlySpan<byte> utf8, int number)
    {
        string text = Encoding.UTF8.GetString(utf8);
        string trimmed = text.Trim();
        if (trimmed.Length == 0 || trimmed[0] is ';' or '#')
        {
            return new PlayerLine(number, text, null, string.Empty, IsBroken: text.Contains('\uFFFD', StringComparison.Ordinal));
        }

        // A section header reads without an entry, so it is as broken as a line that does not read at all.
        List<int> skipped = [];
        IniDocument document = IniDocument.ParseReadable(utf8, skipped);
        return skipped.Count == 0 && document.Entries.Count == 1
            ? new PlayerLine(number, text, document.Entries[0].FullKey, document.Entries[0].Value, IsBroken: false)
            : new PlayerLine(number, text, null, string.Empty, IsBroken: true);
    }
}
