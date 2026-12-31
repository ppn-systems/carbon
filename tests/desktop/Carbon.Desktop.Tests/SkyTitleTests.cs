// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Menu.Backdrop;
using Carbon.Desktop.Menu.Backdrop.Scenery;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The moon and the stars the title shares with the flight, pinned to the cells the title paints.</summary>
public sealed class SkyTitleTests
{
    [Theory]
    [InlineData(1280, 720, 2207825610634891577UL)]
    [InlineData(1920, 1080, 17174385859256535585UL)]
    public void The_title_paints_the_same_moon_and_stars(int width, int height, ulong cells)
    {
        SceneLayout layout = new(CellGrid.For(width, height));
        CellPicture picture = new(layout.Columns, layout.Rows);

        new StarSky().Paint(picture, layout);
        new StarTwinkle().Draw(picture, layout, new SceneMoment(1.25f, 0f, SteadyLight: false));
        new MoonPainter().Paint(picture, layout);

        Fingerprint(picture).Should().Be(cells);
    }

    // FNV-1a over every cell's colour, in reading order.
    private static ulong Fingerprint(CellPicture picture)
    {
        ulong hash = 14695981039346656037UL;
        for (int y = 0; y < picture.Rows; y++)
        {
            for (int x = 0; x < picture.Columns; x++)
            {
                hash = (hash ^ picture.Color(x, y)) * 1099511628211UL;
            }
        }

        return hash;
    }
}
