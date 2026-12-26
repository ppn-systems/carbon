// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Validation;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Validation rules for lower_snake identifiers (<c>[a-z0-9_]{2,48}</c>) of community mod packs (ADR-069).
/// </summary>
public static class ModId
{
    /// <summary>Minimum allowed character length.</summary>
    public const int MinLength = 2;

    /// <summary>Maximum allowed character length.</summary>
    public const int MaxLength = 48;

    /// <summary>Returns <see langword="true"/> when <paramref name="raw"/> matches <c>[a-z0-9_]{2,48}</c>.</summary>
    public static bool IsValid(string? raw) => LowerSnakeCode.Matches(raw, MinLength, MaxLength, startsWithLetter: false);
}
