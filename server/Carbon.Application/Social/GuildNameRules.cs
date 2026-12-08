// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>
/// Guild name and tag rules (ADR-060). A name is cleaned like a chat line (NFC, one space between words), then must be
/// 3 to 20 letters, digits or spaces with at least one letter (Vietnamese letters allowed). A tag is 2 to 4 ASCII
/// letters or digits, stored upper case. Neither may contain a word masked by <c>chat.json</c>.
/// </summary>
public sealed class GuildNameRules(ChatProfanityMask mask)
{
    private readonly ChatProfanityMask _mask = mask ?? throw new ArgumentNullException(nameof(mask));

    /// <summary>Cleans and checks a guild name.</summary>
    /// <param name="raw">The name as typed.</param>
    /// <param name="name">The cleaned name, or empty when refused.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    public bool TryCleanName(string? raw, out string name)
    {
        name = string.Empty;
        if (!ChatTextSanitizer.TryClean(raw, SocialLimits.MaxGuildNameLength, out string clean) ||
            clean.Length < SocialLimits.MinGuildNameLength)
        {
            return false;
        }

        bool hasLetter = false;
        foreach (char c in clean)
        {
            if (char.IsLetter(c))
            {
                hasLetter = true;
            }
            else if (!char.IsDigit(c) && c != ' ')
            {
                return false;
            }
        }

        if (!hasLetter || this.IsMasked(clean))
        {
            return false;
        }

        name = clean;
        return true;
    }

    /// <summary>Cleans and checks a guild tag.</summary>
    /// <param name="raw">The tag as typed.</param>
    /// <param name="tag">The upper case tag, or empty when refused.</param>
    /// <returns><see langword="true"/> when the tag is valid.</returns>
    public bool TryCleanTag(string? raw, out string tag)
    {
        tag = string.Empty;
        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        if (trimmed.Length is < SocialLimits.MinGuildTagLength or > SocialLimits.MaxGuildTagLength)
        {
            return false;
        }

        foreach (char c in trimmed)
        {
            if (!char.IsAsciiLetterOrDigit(c))
            {
                return false;
            }
        }

        string upper = trimmed.ToString().ToUpperInvariant();
        if (this.IsMasked(upper))
        {
            return false;
        }

        tag = upper;
        return true;
    }

    /// <summary>The case-insensitive key that makes a guild name unique.</summary>
    /// <param name="name">A cleaned name.</param>
    /// <returns>The key.</returns>
    public static string NameKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.ToLowerInvariant();
    }

    /// <summary>Masks any listed words inside an already-cleaned guild notice (ADR-066).</summary>
    internal string MaskText(string cleaned) => _mask.Apply(cleaned);

    private bool IsMasked(string text) =>
        !string.Equals(_mask.Apply(text), text, StringComparison.Ordinal) ||
        !string.Equals(_mask.Apply(text.Replace(" ", string.Empty, StringComparison.Ordinal)), text.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
}
