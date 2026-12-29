// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace Carbon.Contracts.Common.Discovery;

/// <summary>
/// Which characters a name in a call may hold (ADR-203 D12). What a stranger sends is shown on the screen, so nothing that
/// steers text is let through: no control, no format or direction mark, no line or paragraph break.
/// </summary>
public static class LanCallName
{
    /// <summary>Gets whether <paramref name="character"/> may stand in a name.</summary>
    public static bool Allows(Rune character) => Rune.GetUnicodeCategory(character) is not (
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned);

    /// <summary>
    /// Writes <paramref name="name"/> in UTF-8 into <paramref name="into"/>, without what <see cref="Allows"/> refuses and
    /// cut between two characters where it does not fit.
    /// </summary>
    /// <returns>How many bytes were written.</returns>
    public static int Write(string? name, Span<byte> into)
    {
        int written = 0;
        foreach (Rune character in (name ?? string.Empty).Trim().EnumerateRunes())
        {
            // A lone surrogate is enumerated as U+FFFD, which is a symbol and stays.
            if (!Allows(character))
            {
                continue;
            }

            if (!character.TryEncodeToUtf8(into[written..], out int length))
            {
                break;
            }

            written += length;
        }

        return written;
    }
}
