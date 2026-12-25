// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A firework is painted in cells of the world grid, within its budget, and lights the ground as it bursts.</summary>
public sealed class FireworkTests
{
    private const float ArtPixel = 1.5f;
    private const int MostVertices = 340;

    private static readonly Vector2 s_launch = new(301.3f, 288.7f);

    [Fact]
    public void A_firework_has_only_whole_art_pixels()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        for (float age = 0f; age < FireworkShape.RiseSeconds + FireworkShape.BurstSeconds; age += 1f / 30f)
        {
            geometry.Clear();
            FireworkView shot = new(s_launch, 2, age);
            FireworkRenderer.Draw(geometry.Batch, in shot, reduceFlashes: false);

            geometry.VertexCount.Should().BeLessThanOrEqualTo(MostVertices, "at {0} s", age);
            foreach (VertexColor vertex in geometry.Vertices)
            {
                IsOnGrid(vertex.Position.X).Should().BeTrue("x {0} at {1} s", vertex.Position.X, age);
                IsOnGrid(vertex.Position.Y).Should().BeTrue("y {0} at {1} s", vertex.Position.Y, age);
            }
        }
    }

    [Fact]
    public void A_burst_lights_the_ground_for_a_moment()
    {
        FireworkShape.Light(FireworkShape.RiseSeconds - 0.01f).Should().Be(0f);
        FireworkShape.Light(FireworkShape.RiseSeconds).Should().Be(FireworkShape.LightIntensity);
        FireworkShape.Light(FireworkShape.RiseSeconds + FireworkShape.LightSeconds).Should().Be(0f);
    }

    [Fact]
    public void A_firework_allocates_nothing_in_a_frame()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        void Frame()
        {
            geometry.Clear();
            FireworkView shot = new(s_launch, 1, 1f);
            FireworkRenderer.Draw(geometry.Batch, in shot, reduceFlashes: false);
        }

        AllocationProbe.Measure(120, warmupIterations: 120, _ => Frame()).Bytes.Should().Be(0);
    }

    private static bool IsOnGrid(float value) => MathF.Abs((value / ArtPixel) - MathF.Round(value / ArtPixel)) < 0.01f;
}
