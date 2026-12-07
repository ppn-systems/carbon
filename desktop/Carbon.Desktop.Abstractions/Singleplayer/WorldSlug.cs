// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Text;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Normalizes arbitrary local world names (including Vietnamese diacritics) into ASCII filesystem-safe folder slugs (ADR-064).
/// </summary>
public static class WorldSlug
{
    private const int MaxSlugLength = 32;
    private const string FallbackSlug = "world";

    /// <summary>
    /// Converts a user-entered world display name into a lower-kebab ASCII slug clamped to 32 characters.
    /// </summary>
    /// <param name="name">World display name.</param>
    /// <returns>Normalized non-empty slug (falls back to <c>"world"</c>).</returns>
    public static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return FallbackSlug;
        }

        string decomposed = name.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new(decomposed.Length);
        bool lastDash = false;
        for (int i = 0; i < decomposed.Length; i++)
        {
            char raw = decomposed[i];
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            char c = raw switch
            {
                'đ' or 'Đ' => 'd',
                _ => char.ToLowerInvariant(raw),
            };
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                _ = sb.Append(c);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                _ = sb.Append('-');
                lastDash = true;
            }
        }

        string baseSlug = sb.ToString().Trim('-');
        if (baseSlug.Length == 0)
        {
            return FallbackSlug;
        }

        if (baseSlug.Length > MaxSlugLength)
        {
            baseSlug = baseSlug[..MaxSlugLength].TrimEnd('-');
            if (baseSlug.Length == 0)
            {
                return FallbackSlug;
            }
        }

        if (IsReservedWindowsDeviceName(baseSlug))
        {
            return $"world-{baseSlug}";
        }

        return baseSlug;
    }

    private static bool IsReservedWindowsDeviceName(string slug) => slug switch
    {
        "con" or "prn" or "aux" or "nul"
            or "com1" or "com2" or "com3" or "com4" or "com5" or "com6" or "com7" or "com8" or "com9"
            or "lpt1" or "lpt2" or "lpt3" or "lpt4" or "lpt5" or "lpt6" or "lpt7" or "lpt8" or "lpt9" => true,
        _ => false,
    };
}
