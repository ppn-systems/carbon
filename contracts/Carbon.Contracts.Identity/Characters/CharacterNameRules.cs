// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;

namespace Carbon.Contracts.Identity.Characters;

/// <summary>
/// Authoritative character name rules shared across server, desktop client, and tests:
/// 2-20 characters consisting strictly of lowercase ASCII letters <c>a-z</c> and digits <c>0-9</c>
/// (no uppercase letters, underscores, whitespace, or diacritics).
/// </summary>
public static class CharacterNameRules
{
    /// <summary>Minimum number of characters required for a character name.</summary>
    public const int MinLength = 2;

    /// <summary>Maximum number of characters permitted in a character name.</summary>
    public const int MaxLength = CharacterNameLimits.MaxLength;

    /// <summary>Determines whether <paramref name="ch"/> is allowed in a character name (<c>a-z</c> or <c>0-9</c>).</summary>
    /// <param name="ch">Candidate character.</param>
    /// <returns><see langword="true"/> when <paramref name="ch"/> is a lowercase ASCII letter or digit.</returns>
    public static bool IsAllowedChar(char ch) => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9');

    /// <summary>
    /// Normalizes a typed UI input character by converting ASCII uppercase <c>A-Z</c> to lowercase <c>a-z</c>.
    /// Non-ASCII accented characters, whitespace, underscores, and symbols are returned unchanged so input filtering rejects them.
    /// </summary>
    /// <param name="ch">Typed character.</param>
    /// <returns>Normalized character ready for <see cref="IsAllowedChar"/> validation.</returns>
    public static char NormalizeInputChar(char ch) => ch is >= 'A' and <= 'Z' ? (char)(ch + ('a' - 'A')) : ch;

    /// <summary>Validates <paramref name="name"/> strictly without trimming or case folding.</summary>
    /// <param name="name">Candidate character name.</param>
    /// <returns><see cref="CharacterNameValidationError.None"/> when valid; otherwise the first failing rule.</returns>
    public static CharacterNameValidationError Validate(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length is < MinLength or > MaxLength)
        {
            return CharacterNameValidationError.Length;
        }

        for (int i = 0; i < name.Length; i++)
        {
            if (!IsAllowedChar(name[i]))
            {
                return CharacterNameValidationError.InvalidCharacters;
            }
        }

        return CharacterNameValidationError.None;
    }

    /// <summary>Determines whether <paramref name="name"/> satisfies all character name rules.</summary>
    /// <param name="name">Candidate character name.</param>
    /// <returns><see langword="true"/> when valid.</returns>
    public static bool IsValid(string? name) => Validate(name) == CharacterNameValidationError.None;
}
