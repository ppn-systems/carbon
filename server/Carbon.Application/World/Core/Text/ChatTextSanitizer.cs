// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace Carbon.Application.World.Core.Text;

/// <summary>
/// Cleans player text before it is routed (ADR-058): Unicode NFC (so Vietnamese typed with combining marks counts and
/// renders like precomposed text), control and format characters removed (newlines, bidi overrides, zero-width
/// characters), whitespace runs collapsed to one space, trimmed, and refused when empty or longer than the limit.
/// </summary>
public static class ChatTextSanitizer
{
    /// <summary>Cleans <paramref name="raw"/>.</summary>
    /// <param name="raw">The text as received.</param>
    /// <param name="maxLength">Longest accepted result in UTF-16 code units.</param>
    /// <param name="clean">The cleaned text, or empty when refused.</param>
    /// <returns><see langword="false"/> when nothing printable is left or the result is too long.</returns>
    public static bool TryClean(string? raw, int maxLength, out string clean)
    {
        clean = string.Empty;
        if (string.IsNullOrEmpty(raw) || maxLength <= 0)
        {
            return false;
        }

        // A wildly oversized payload is refused before normalizing it.
        if (raw.Length > maxLength * 4)
        {
            return false;
        }

        // Lone surrogates first: normalization refuses malformed UTF-16.
        string wellFormed = DropLoneSurrogates(raw);
        string normalized = wellFormed.IsNormalized(NormalizationForm.FormC) ? wellFormed : wellFormed.Normalize(NormalizationForm.FormC);
        StringBuilder sb = new(normalized.Length);
        bool pendingSpace = false;
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            UnicodeCategory category = char.GetUnicodeCategory(c);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
                || char.IsWhiteSpace(c))
            {
                // Tabs and newlines become a space; everything else in these categories is dropped.
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = sb.Length > 0;
                }

                continue;
            }

            if (char.IsHighSurrogate(c))
            {
                // A well-formed pair (lone halves were dropped above).
                AppendPending(sb, ref pendingSpace);
                _ = sb.Append(c).Append(normalized[i + 1]);
                i++;
                continue;
            }

            AppendPending(sb, ref pendingSpace);
            _ = sb.Append(c);
        }

        if (sb.Length == 0 || sb.Length > maxLength)
        {
            return false;
        }

        clean = sb.ToString();
        return true;
    }

    /// <summary>Cleans a character name the way chat compares names: trimmed, 1 to <paramref name="maxLength"/> letters, digits or underscores.</summary>
    /// <param name="raw">The name as received.</param>
    /// <param name="maxLength">Longest accepted name.</param>
    /// <param name="name">The trimmed name, or empty when refused.</param>
    /// <returns><see langword="false"/> when the name cannot be a character name.</returns>
    public static bool TryCleanName(string? raw, int maxLength, out string name)
    {
        name = string.Empty;
        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        if (trimmed.IsEmpty || trimmed.Length > maxLength)
        {
            return false;
        }

        foreach (char c in trimmed)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                return false;
            }
        }

        name = trimmed.ToString();
        return true;
    }

    private static string DropLoneSurrogates(string text)
    {
        StringBuilder? sb = null;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            bool pair = char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
            bool lone = !pair && char.IsSurrogate(c);
            if (lone)
            {
                sb ??= new StringBuilder(text, 0, i, text.Length);
                continue;
            }

            if (sb is not null)
            {
                _ = sb.Append(c);
                if (pair)
                {
                    _ = sb.Append(text[i + 1]);
                }
            }

            if (pair)
            {
                i++;
            }
        }

        return sb?.ToString() ?? text;
    }

    private static void AppendPending(StringBuilder sb, ref bool pendingSpace)
    {
        if (pendingSpace)
        {
            _ = sb.Append(' ');
            pendingSpace = false;
        }
    }
}
