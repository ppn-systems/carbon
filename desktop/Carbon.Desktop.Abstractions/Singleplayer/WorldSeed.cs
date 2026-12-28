// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Deterministic 64-bit local world seed value object parsed from numeric input, FNV-1a hashed from text,
/// or randomly generated when blank (ADR-064).
/// </summary>
public readonly record struct WorldSeed(ulong Value)
{
    private const ulong FnvOffsetBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    // Always nine digits: short enough to read out to a friend and to type again.
    private const long SmallestDrawn = 100_000_000;

    /// <summary>Draws a new seed as the text of the seed field.</summary>
    public static string Draw() => Random.Shared.NextInt64(SmallestDrawn, SmallestDrawn * 10).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Converts user-supplied seed text into a deterministic non-zero <see cref="ulong"/> seed, or generates
    /// a random seed when left blank.
    /// </summary>
    /// <param name="rawSeed">Optional user-entered seed string (numeric or arbitrary text).</param>
    /// <returns>The resolved seed value.</returns>
    public static ulong Resolve(string? rawSeed)
    {
        if (string.IsNullOrWhiteSpace(rawSeed))
        {
            return unchecked((ulong)Random.Shared.NextInt64(1, long.MaxValue));
        }

        ReadOnlySpan<char> trimmed = rawSeed.AsSpan().Trim();
        if (ulong.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong numericSeed))
        {
            return numericSeed;
        }

        int maxBytes = Encoding.UTF8.GetMaxByteCount(trimmed.Length);
        Span<byte> stackBuffer = maxBytes <= 256 ? stackalloc byte[256] : new byte[maxBytes];
        int written = Encoding.UTF8.GetBytes(trimmed, stackBuffer);
        ReadOnlySpan<byte> utf8 = stackBuffer[..written];

        ulong hash = FnvOffsetBasis;
        for (int i = 0; i < utf8.Length; i++)
        {
            hash ^= utf8[i];
            hash *= FnvPrime;
        }

        return hash == 0UL ? 1UL : hash;
    }
}
