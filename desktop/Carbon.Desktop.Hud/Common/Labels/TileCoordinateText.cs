// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization.Text;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>A tile's coordinates as the HUD writes them, under the clock and on the world map.</summary>
internal static class TileCoordinateText
{
    /// <summary>Formats tile coordinates as <c>"X, Y"</c> into <paramref name="buffer"/> without allocating.</summary>
    internal static ReadOnlySpan<char> Format(int tileX, int tileY, Span<char> buffer)
    {
        int xLen = NumberText.Ungrouped(tileX, buffer);
        if (xLen == 0 || xLen + 2 >= buffer.Length)
        {
            return [];
        }

        buffer[xLen] = ',';
        buffer[xLen + 1] = ' ';
        int yLen = NumberText.Ungrouped(tileY, buffer[(xLen + 2)..]);
        return yLen > 0
            ? buffer[..(xLen + 2 + yLen)]
            : [];
    }
}
