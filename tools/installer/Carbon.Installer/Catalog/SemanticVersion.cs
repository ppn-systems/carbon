// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Installer.Catalog;

/// <summary>Parsed semantic version supporting prerelease ordering.</summary>
public readonly record struct SemanticVersion(int Major, int Minor, int Patch, string Prerelease) : IComparable<SemanticVersion>
{
    /// <summary>Attempts to parse a semantic version string (with optional leading <c>v</c>).</summary>
    public static bool TryParse(string? raw, out SemanticVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string trimmed = raw.Trim().TrimStart('v', 'V');
        int plusIdx = trimmed.IndexOf('+', StringComparison.Ordinal);
        if (plusIdx >= 0)
        {
            trimmed = trimmed[..plusIdx];
        }

        string prerelease = string.Empty;
        int dashIdx = trimmed.IndexOf('-', StringComparison.Ordinal);
        if (dashIdx >= 0)
        {
            prerelease = trimmed[(dashIdx + 1)..];
            trimmed = trimmed[..dashIdx];
        }

        string[] parts = trimmed.Split('.');
        if (parts.Length < 2 || parts.Length > 3)
        {
            return false;
        }

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor))
        {
            return false;
        }

        int patch = 0;
        if (parts.Length == 3 && !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch))
        {
            return false;
        }

        version = new SemanticVersion(major, minor, patch, prerelease);
        return true;
    }

    /// <inheritdoc />
    public int CompareTo(SemanticVersion other)
    {
        int cmp = this.Major.CompareTo(other.Major);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = this.Minor.CompareTo(other.Minor);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = this.Patch.CompareTo(other.Patch);
        if (cmp != 0)
        {
            return cmp;
        }

        bool thisStable = string.IsNullOrEmpty(this.Prerelease);
        bool otherStable = string.IsNullOrEmpty(other.Prerelease);
        if (thisStable != otherStable)
        {
            return thisStable ? 1 : -1;
        }

        return string.Compare(this.Prerelease, other.Prerelease, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public override string ToString() =>
        string.IsNullOrEmpty(this.Prerelease)
            ? string.Create(CultureInfo.InvariantCulture, $"{this.Major}.{this.Minor}.{this.Patch}")
            : string.Create(CultureInfo.InvariantCulture, $"{this.Major}.{this.Minor}.{this.Patch}-{this.Prerelease}");

    /// <summary>Returns whether <paramref name="left"/> precedes <paramref name="right"/>.</summary>
    public static bool operator <(SemanticVersion left, SemanticVersion right) => left.CompareTo(right) < 0;

    /// <summary>Returns whether <paramref name="left"/> precedes or equals <paramref name="right"/>.</summary>
    public static bool operator <=(SemanticVersion left, SemanticVersion right) => left.CompareTo(right) <= 0;

    /// <summary>Returns whether <paramref name="left"/> follows <paramref name="right"/>.</summary>
    public static bool operator >(SemanticVersion left, SemanticVersion right) => left.CompareTo(right) > 0;

    /// <summary>Returns whether <paramref name="left"/> follows or equals <paramref name="right"/>.</summary>
    public static bool operator >=(SemanticVersion left, SemanticVersion right) => left.CompareTo(right) >= 0;
}
