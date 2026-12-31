// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The meadow gets the gust the crowns get (docs/art/look.md, one wind).</summary>
public sealed class MeadowGustTests
{
    private const float ArtPixel = 1.5f;

    [Fact]
    public void A_blade_and_a_crown_at_one_place_feel_one_gust()
    {
        // Far from the spawn, where the numbers of the two computations are large.
        Vector2 place = new(186_240f, -92_416f);
        float calm = 0f;
        float blown = 0f;
        int lull = 0;
        int gusts = 0;
        for (int i = 0; i < 400; i++)
        {
            WindField wind = new(i * 0.05f, 0f);
            float crown = wind.Gust(place);
            int blade = TerrainShader.BladeShift(place, in wind, 1f, ArtPixel);
            blade.Should().BeInRange(-2, 2, "a blade never leans further than two art pixels");
            if (crown > 0.9f)
            {
                gusts++;
                blown += blade;
            }
            else if (crown < 0.05f)
            {
                lull++;
                calm += blade;
            }
        }

        gusts.Should().BeGreaterThan(20);
        lull.Should().BeGreaterThan(20);
        (blown / gusts).Should().BeGreaterThanOrEqualTo(1f, "the gust that bends the crown bends the grass");
        (calm / lull).Should().BeLessThan(0.5f, "the grass stands while the crown rests");
    }

    [Fact]
    public void A_still_wind_and_an_upright_vertex_move_nothing()
    {
        WindField wind = new(3f, 0f);
        TerrainShader.BladeShift(Vector2.Zero, in wind, 0f, ArtPixel).Should().Be(0);
        TerrainShader.BladeShift(Vector2.Zero, default, 1f, ArtPixel).Should().Be(0);
    }
}
