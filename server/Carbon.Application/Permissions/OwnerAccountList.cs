// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Identity;
using Carbon.Contracts.Identity;

namespace Carbon.Application.Permissions;

/// <summary>The accounts the operator listed as owners (<c>CARBON_OWNER_ACCOUNTS</c>, ADR-137).</summary>
public static class OwnerAccountList
{
    /// <summary>Reads the names of a list separated by commas or semicolons, each once, in the order listed.</summary>
    public static IReadOnlyList<string> Parse(string? csv)
    {
        List<string> names = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in (csv ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (seen.Add(name))
            {
                names.Add(name);
            }
        }

        return [.. names];
    }

    /// <summary>Gets whether a player could register <paramref name="name"/>.</summary>
    public static bool IsRegistrable(string name) =>
        AuthService.IsValidIdentifier(name, CharacterNameRules.MinLength, AuthService.MaxUsernameLength);

    /// <summary>Gets whether the desktop client's name field, which takes a character name, can hold <paramref name="name"/>.</summary>
    public static bool DesktopCanSignIn(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (char typed in name)
        {
            if (!CharacterNameRules.IsAllowedChar(CharacterNameRules.NormalizeInputChar(typed)))
            {
                return false;
            }
        }

        return name.Length is >= CharacterNameRules.MinLength and <= CharacterNameRules.MaxLength;
    }
}
