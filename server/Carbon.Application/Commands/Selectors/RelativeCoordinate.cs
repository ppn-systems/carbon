// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Application.Commands.Selectors;

/// <summary>
/// Absolute or tilde-relative coordinate component (<c>~</c>, <c>~10</c>, <c>~-5</c>, or <c>120</c>).
/// </summary>
public readonly record struct RelativeCoordinate(float Value, bool IsRelative)
{
    /// <summary>Parses a single coordinate token as either relative (<c>~[offset]</c>) or absolute float.</summary>
    public static bool TryParse(string? token, out RelativeCoordinate coordinate)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            coordinate = default;
            return false;
        }

        ReadOnlySpan<char> span = token.AsSpan().Trim();
        if (span[0] == '~')
        {
            ReadOnlySpan<char> rest = span[1..];
            if (rest.IsEmpty)
            {
                coordinate = new RelativeCoordinate(0f, IsRelative: true);
                return true;
            }

            if (float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float offset) &&
                float.IsFinite(offset))
            {
                coordinate = new RelativeCoordinate(offset, IsRelative: true);
                return true;
            }

            coordinate = default;
            return false;
        }

        if (float.TryParse(span, NumberStyles.Float, CultureInfo.InvariantCulture, out float abs) &&
            float.IsFinite(abs))
        {
            coordinate = new RelativeCoordinate(abs, IsRelative: false);
            return true;
        }

        coordinate = default;
        return false;
    }

    /// <summary>Resolves the final coordinate against <paramref name="origin"/> when relative.</summary>
    public float Resolve(float origin) => this.IsRelative ? origin + this.Value : this.Value;
}
