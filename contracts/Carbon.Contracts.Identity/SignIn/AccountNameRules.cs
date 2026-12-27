// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Contracts.Identity.SignIn;

/// <summary>
/// What an account may be called: ASCII letters, digits or underscores, from the shortest character name to
/// <see cref="MaxLength"/>.
/// </summary>
public static class AccountNameRules
{
    /// <summary>The longest name an account may have.</summary>
    public const int MaxLength = 24;

    /// <summary>Gets whether <paramref name="value"/>, trimmed, may name an account.</summary>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (trimmed.Length < CharacterNameRules.MinLength || trimmed.Length > MaxLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool ok = c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }
}
