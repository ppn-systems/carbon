// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

/// <summary>Per-rig death styles (ADR-063): how each ends up as a body, on one timeline per rank.</summary>
public sealed class MonsterDeathStyleTests
{
    private static readonly MonsterDeathTimeline s_ordinary = MonsterDeathTimeline.For(MonsterRank.Normal, low: false);

    [Fact]
    public void Sample_Collapse_SinksToAThirdOfItsHeightWithoutTipping()
    {
        MonsterDeathFrame body = At(0.5f, MonsterDeathStyle.Collapse);

        body.Scale.Y.Should().BeApproximately(0.35f, 0.001f);
        body.TiltRadians.Should().Be(0f);
        body.Opacity.Should().Be(1f);
    }

    [Fact]
    public void Sample_Splat_IsFlatByAHundredAndTwentyMillisecondsAndStaysSo()
    {
        foreach (float t in new[] { 0.121f, 0.5f })
        {
            MonsterDeathFrame body = At(t, MonsterDeathStyle.Splat);
            body.Scale.X.Should().BeApproximately(1.6f, 0.001f);
            body.Scale.Y.Should().BeApproximately(0.3f, 0.001f);
            body.TiltRadians.Should().Be(0f);
        }
    }

    [Fact]
    public void Sample_Dissolve_LeavesInFourStepsOverHalfASecondKeepingItsShape()
    {
        float[] alphas = [At(0.45f, MonsterDeathStyle.Dissolve).Opacity, At(0.55f, MonsterDeathStyle.Dissolve).Opacity,
            At(0.7f, MonsterDeathStyle.Dissolve).Opacity, At(0.8f, MonsterDeathStyle.Dissolve).Opacity];

        alphas.Should().Equal(1f, 0.75f, 0.5f, 0.25f);
        At(0.8f, MonsterDeathStyle.Dissolve).Scale.Should().Be(Vector2.One);
    }

    [Fact]
    public void Sample_Topple_FallsOnItsSideKeepingItsHeight()
    {
        MonsterDeathFrame body = At(0.5f, MonsterDeathStyle.Topple);

        body.TiltRadians.Should().BeApproximately(MonsterDeathPose.ToppleRadians, 0.001f);
        body.Scale.Y.Should().BeGreaterThan(0.9f);
    }

    [Theory]
    [InlineData(MonsterDeathStyle.Collapse)]
    [InlineData(MonsterDeathStyle.Splat)]
    [InlineData(MonsterDeathStyle.Dissolve)]
    [InlineData(MonsterDeathStyle.Topple)]
    public void Sample_EveryStyle_HoldsTheFlashThenLeaves(MonsterDeathStyle style)
    {
        At(0.01f, style).HitFlash.Should().Be(1f);
        At(0.01f, style).Scale.Should().Be(Vector2.One, "the body holds its shape under the flash");
        At(0.06f, style).HitFlash.Should().Be(0f);
        At(DyingMonsterView.OrdinaryDeathSeconds, style).Opacity.Should().Be(0f);
    }

    private static MonsterDeathFrame At(float t, MonsterDeathStyle style) => MonsterDeathPose.Sample(t, style, in s_ordinary, reduceMotion: false);

    [Theory]
    [InlineData(null, MonsterDeathStyle.Collapse, true)]
    [InlineData("splat", MonsterDeathStyle.Splat, true)]
    [InlineData("Topple", MonsterDeathStyle.Topple, true)]
    [InlineData("melt", MonsterDeathStyle.Collapse, false)]
    [InlineData("7", MonsterDeathStyle.Collapse, false)]
    public void TryParseStyle_Name_ParsesKnownStylesOnly(string? name, MonsterDeathStyle expected, bool ok)
    {
        MonsterDeathPose.TryParseStyle(name, out MonsterDeathStyle style).Should().Be(ok);
        if (ok)
        {
            style.Should().Be(expected);
        }
    }

    [Fact]
    public void ShippedRigs_Oozes_Splat()
    {
        string root = VectorArtValidator.TryFindArtRootDirectory()!;
        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(root);
        lib.TryGetMonster(101, out CompiledVectorRig? slime).Should().BeTrue();
        slime!.DeathStyle.Should().Be(MonsterDeathStyle.Splat);
        lib.TryGetMonster(103, out CompiledVectorRig? wolf).Should().BeTrue();
        wolf!.DeathStyle.Should().Be(MonsterDeathStyle.Collapse, "a rig without deathStyle keeps the original collapse");
    }
}
