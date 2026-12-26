// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Primitives.Validation;

/// <summary>The check of a lower_snake code (<c>a-z</c>, <c>0-9</c>, <c>_</c>).</summary>
public static class LowerSnakeCode
{
    /// <summary>Whether <paramref name="value"/> is such a code within the limits of its caller.</summary>
    /// <param name="value">The code.</param>
    /// <param name="minLength">Fewest characters.</param>
    /// <param name="maxLength">Most characters.</param>
    /// <param name="startsWithLetter">Whether the first character must be <c>a-z</c>.</param>
    public static bool Matches(string? value, int minLength, int maxLength, bool startsWithLetter)
    {
        if (value is null || value.Length < minLength || value.Length > maxLength ||
            (startsWithLetter && (value.Length == 0 || value[0] is < 'a' or > 'z')))
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'))
            {
                return false;
            }
        }

        return true;
    }
}
