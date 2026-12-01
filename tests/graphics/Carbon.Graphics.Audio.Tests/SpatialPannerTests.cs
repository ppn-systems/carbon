// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Audio.Spatial;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class SpatialPannerTests
{
    [Fact]
    public void Compute_NearbySource_FullGainCentred()
    {
        SpatialPanner.Compute(Vector2.Zero, new Vector2(0f, 20f), 600f, out float gain, out float pan).Should().BeTrue();
        gain.Should().Be(1f);
        pan.Should().Be(0f);
    }

    [Fact]
    public void Compute_RightSide_PansRightAndAttenuates()
    {
        SpatialPanner.Compute(Vector2.Zero, new Vector2(300f, 0f), 600f, out float gain, out float pan).Should().BeTrue();
        pan.Should().BeGreaterThan(0f).And.BeLessThanOrEqualTo(SpatialPanner.MaxPan);
        gain.Should().BeGreaterThan(0f).And.BeLessThan(1f);

        SpatialPanner.Compute(Vector2.Zero, new Vector2(-300f, 0f), 600f, out _, out float left);
        left.Should().BeApproximately(-pan, 1e-6f);
    }

    [Fact]
    public void Compute_BeyondMaxDistance_IsCulled()
    {
        SpatialPanner.Compute(Vector2.Zero, new Vector2(0f, 700f), 600f, out float gain, out _).Should().BeFalse();
        gain.Should().Be(0f);
    }

    [Fact]
    public void Compute_GainFallsWithDistance()
    {
        SpatialPanner.Compute(Vector2.Zero, new Vector2(200f, 0f), 800f, out float near, out _);
        SpatialPanner.Compute(Vector2.Zero, new Vector2(600f, 0f), 800f, out float far, out _);
        far.Should().BeLessThan(near);
    }
}
