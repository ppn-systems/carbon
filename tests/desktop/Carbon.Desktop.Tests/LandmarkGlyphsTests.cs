// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Minimap.Pins;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Places are told apart by their shapes alone (prompt 307 D9).</summary>
public sealed class LandmarkGlyphsTests
{
    private const int Width = 16;
    private const int Height = 12;

    [Fact]
    public void The_signs_of_places_differ_in_black()
    {
        List<(string Name, bool[] Mask)> signs = [("Airship", Mask(LandmarkGlyphs.AirshipSilhouette))];
        foreach (MapLandmarkKind kind in Enum.GetValues<MapLandmarkKind>())
        {
            // A remembered balloon is the airship's own sign.
            if (kind is not (MapLandmarkKind.None or MapLandmarkKind.Balloon))
            {
                signs.Add((kind.ToString(), Mask(LandmarkGlyphs.Silhouette(kind))));
            }
        }

        for (int a = 0; a < signs.Count; a++)
        {
            for (int b = a + 1; b < signs.Count; b++)
            {
                int different = 0;
                for (int i = 0; i < Width * Height; i++)
                {
                    different += signs[a].Mask[i] == signs[b].Mask[i] ? 0 : 1;
                }

                different.Should().BeGreaterThanOrEqualTo(16, $"{signs[a].Name} and {signs[b].Name} are told apart without colour");
            }
        }
    }

    // The sign filled black, standing on the middle of the bottom of the frame.
    private static bool[] Mask(ReadOnlySpan<string> rows)
    {
        rows.Length.Should().BeLessThanOrEqualTo(Height);
        bool[] mask = new bool[Width * Height];
        for (int row = 0; row < rows.Length; row++)
        {
            rows[row].Length.Should().Be(rows[0].Length).And.BeLessThanOrEqualTo(Width);
            for (int column = 0; column < rows[row].Length; column++)
            {
                mask[((Height - rows.Length + row) * Width) + ((Width - rows[row].Length) / 2) + column] = rows[row][column] != '.';
            }
        }

        return mask;
    }
}
