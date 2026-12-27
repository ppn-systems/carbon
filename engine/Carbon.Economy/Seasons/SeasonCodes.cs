// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Seasons;

namespace Carbon.Economy.Seasons;

/// <summary>The config and locale codes of the seasons.</summary>
public static class SeasonCodes
{
    private static readonly string[] s_codes = ["none", "tet", "hung_kings", "mid_autumn", "halloween", "christmas"];

    /// <summary>Gets the lower_snake code of <paramref name="season"/>.</summary>
    public static string Of(SeasonKind season) => s_codes[(int)season < s_codes.Length ? (int)season : 0];

    /// <summary>Finds the season of <paramref name="code"/>; <see cref="SeasonKind.None"/> is found as <c>none</c>.</summary>
    public static bool TryParse(string? code, out SeasonKind season)
    {
        int index = Array.FindIndex(s_codes, known => string.Equals(known, code, StringComparison.OrdinalIgnoreCase));
        season = index < 0 ? SeasonKind.None : (SeasonKind)index;
        return index >= 0;
    }
}
