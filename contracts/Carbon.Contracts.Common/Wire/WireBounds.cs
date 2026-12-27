// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Carbon.Contracts.Common.Wire;

/// <summary>
/// The bounds a client packet checks on itself before its handler runs (ADR-191 D6). Every check fails on
/// <see langword="null"/> and allocates nothing.
/// </summary>
public static class WireBounds
{
    /// <summary>Whether <paramref name="value"/> is a text of at most <paramref name="maxLength"/> characters.</summary>
    public static bool Text([NotNullWhen(true)] string? value, int maxLength) => value is not null && value.Length <= maxLength;

    /// <summary>
    /// Whether <paramref name="value"/> is a text of at most <paramref name="maxLength"/> characters that also takes at
    /// most <paramref name="maxUtf8Bytes"/> bytes on the wire: an id, whose characters are one byte each.
    /// </summary>
    public static bool Text([NotNullWhen(true)] string? value, int maxLength, int maxUtf8Bytes) =>
        Text(value, maxLength) && Encoding.UTF8.GetByteCount(value) <= maxUtf8Bytes;

    /// <summary>Whether <paramref name="items"/> is a list of at most <paramref name="maxCount"/> entries.</summary>
    public static bool Count<T>([NotNullWhen(true)] T[]? items, int maxCount) => items is not null && items.Length <= maxCount;

    /// <summary>Whether <paramref name="rows"/> is a list of at most <paramref name="maxCount"/> rows, none of them missing.</summary>
    public static bool Rows<T>([NotNullWhen(true)] T?[]? rows, int maxCount)
        where T : class
    {
        if (rows is null || rows.Length > maxCount)
        {
            return false;
        }

        foreach (T? row in rows)
        {
            if (row is null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether <paramref name="items"/> holds at most <paramref name="maxCount"/> ids, each within
    /// <paramref name="maxItemLength"/> characters and as many bytes.
    /// </summary>
    public static bool Ids([NotNullWhen(true)] string?[]? items, int maxCount, int maxItemLength)
    {
        if (items is null || items.Length > maxCount)
        {
            return false;
        }

        foreach (string? item in items)
        {
            if (!Text(item, maxItemLength, maxItemLength))
            {
                return false;
            }
        }

        return true;
    }
}
