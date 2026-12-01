// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.VectorArt.Animation;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class MonsterHurtPoseTests
{
    [Fact]
    public void Sample_AtPeak_OffsetIsFour()
    {
        (float offset, System.Numerics.Vector2 stretch) = MonsterHurtPose.Sample(hitAge: 0.04f, amplitude: 1f);

        offset.Should().BeApproximately(4f, 0.05f);
        stretch.X.Should().BeApproximately(1.12f, 0.005f);
        stretch.Y.Should().BeApproximately(0.88f, 0.005f);
    }

    [Fact]
    public void Sample_AfterDuration_IsIdentity()
    {
        (float offset, System.Numerics.Vector2 stretch) = MonsterHurtPose.Sample(hitAge: 0.18f, amplitude: 1f);

        offset.Should().Be(0f);
        stretch.Should().Be(System.Numerics.Vector2.One);
    }

    [Fact]
    public void Sample_BossAmplitude_ScalesOffset()
    {
        (float offset, System.Numerics.Vector2 _) = MonsterHurtPose.Sample(hitAge: 0.04f, amplitude: 0.4f);

        offset.Should().BeApproximately(1.6f, 0.05f);
    }

    [Fact]
    public void Sample_NegativeAge_IsIdentity()
    {
        (float offset, System.Numerics.Vector2 stretch) = MonsterHurtPose.Sample(hitAge: -0.01f, amplitude: 1f);

        offset.Should().Be(0f);
        stretch.Should().Be(System.Numerics.Vector2.One);
    }
}
