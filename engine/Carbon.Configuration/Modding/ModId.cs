// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Validated lower_snake identifier value object (<c>[a-z0-9_]{2,48}</c>) for a community mod pack (ADR-069).
/// </summary>
public readonly record struct ModId
{
    /// <summary>Minimum allowed character length.</summary>
    public const int MinLength = 2;

    /// <summary>Maximum allowed character length.</summary>
    public const int MaxLength = 48;

    private ModId(string value) => this.Value = value;

    /// <summary>Gets the validated lower_snake identifier string.</summary>
    public string Value { get; }

    /// <summary>Returns <see langword="true"/> when <paramref name="raw"/> matches <c>[a-z0-9_]{2,48}</c>.</summary>
    public static bool IsValid(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (!((c is >= 'a' and <= 'z') || (c is >= '0' and <= '9') || c == '_'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Attempts to parse <paramref name="raw"/> into a validated <see cref="ModId"/>.</summary>
    public static bool TryParse(string? raw, out ModId modId)
    {
        if (IsValid(raw))
        {
            modId = new ModId(raw!);
            return true;
        }

        modId = default;
        return false;
    }

    /// <summary>Parses <paramref name="raw"/> or throws <see cref="InvalidDataException"/> when malformed.</summary>
    public static ModId Parse(string raw) =>
        TryParse(raw, out ModId id)
            ? id
            : throw new InvalidDataException($"Mod id '{raw}' must be {MinLength}..{MaxLength} chars matching [a-z0-9_].");

    /// <inheritdoc />
    public override string ToString() => this.Value ?? string.Empty;
}
