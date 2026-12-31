// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The light a puddle gives back after dark.</summary>
public sealed class PuddleGleamTests
{
    private static readonly PuddleSpot s_spot = new(Vector2.Zero, 40, 24, 7u);

    [Fact]
    public void A_puddle_gives_back_the_colour_of_its_light()
    {
        ColorRgba blue = new(60, 90, 255, 255);

        VertexColor[] near = Gleam(new PointLight(s_spot.Middle + new Vector2(30f, 0f), 200f, blue, 1f));
        VertexColor[] far = Gleam(new PointLight(s_spot.Middle + new Vector2(150f, 0f), 200f, blue, 1f));
        VertexColor[] west = Gleam(new PointLight(s_spot.Middle - new Vector2(30f, 0f), 200f, blue, 1f));
        VertexColor[] moon = Gleam(new PointLight(s_spot.Middle + new Vector2(300f, 0f), 200f, blue, 1f));

        near.Should().NotBeEmpty().And.OnlyContain(v => Channel(v, 16) > Channel(v, 0), "the water is blue as the light is");
        near.Should().OnlyContain(v => Channel(v, 0) > blue.R, "and paler than the light");
        far.Max(v => Channel(v, 24)).Should().BeLessThan(near.Max(v => Channel(v, 24)), "a further light is weaker");
        near.Average(v => v.Position.X).Should().BeGreaterThan(west.Average(v => v.Position.X), "the run lies toward its lamp");
        moon.Should().NotBeEmpty().And.OnlyContain(v => Channel(v, 0) == 0xEA, "with no light reaching it, the moon stays");
    }

    private static int Channel(VertexColor vertex, int shift) => (int)((vertex.Color >> shift) & 0xFF);

    private static VertexColor[] Gleam(PointLight light)
    {
        PuddleShape shape = new();
        shape.Fill(s_spot, 1f);
        using GeometryCapture capture = new();
        List<PointLight> lights = [light];
        return [.. capture.Draw(batch => PuddleGleam.Draw(batch, in s_spot, shape, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(lights), 1f))];
    }
}
