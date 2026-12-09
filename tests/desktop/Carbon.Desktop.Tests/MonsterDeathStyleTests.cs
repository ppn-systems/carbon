// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

/// <summary>Per-rig death styles (ADR-063): each style reshapes the shared flash and fade timeline.</summary>
public sealed class MonsterDeathStyleTests
{
    private const float Late = DyingMonsterView.DeathDurationSeconds * 0.95f;

    [Theory]
    [InlineData(0.02f)]
    [InlineData(0.3f)]
    [InlineData(Late)]
    public void Sample_Collapse_MatchesTheOriginalTimeline(float t)
    {
        (float flash, float scaleY, float tilt, float opacity) = MonsterDeathPose.Sample(t);
        (float styledFlash, Vector2 scale, float styledTilt, float rise, float styledOpacity) = MonsterDeathPose.Sample(t, MonsterDeathStyle.Collapse);

        (styledFlash, scale, styledTilt, rise, styledOpacity).Should().Be((flash, new Vector2(1f, scaleY), tilt, 0f, opacity));
    }

    [Fact]
    public void Sample_Splat_SpreadsWideAndFlatWithoutTipping()
    {
        (_, Vector2 scale, float tilt, _, _) = MonsterDeathPose.Sample(Late, MonsterDeathStyle.Splat);
        scale.X.Should().BeGreaterThan(1.3f);
        scale.Y.Should().BeLessThan(0.4f);
        tilt.Should().Be(0f);
    }

    [Fact]
    public void Sample_Dissolve_ThinsAndRises()
    {
        (_, Vector2 scale, float tilt, float rise, _) = MonsterDeathPose.Sample(Late, MonsterDeathStyle.Dissolve);
        scale.X.Should().BeLessThan(0.8f);
        rise.Should().BeGreaterThan(0.3f);
        tilt.Should().Be(0f);
    }

    [Fact]
    public void Sample_Topple_FallsOnItsSideKeepingItsHeight()
    {
        (_, Vector2 scale, float tilt, _, _) = MonsterDeathPose.Sample(Late, MonsterDeathStyle.Topple);
        tilt.Should().BeGreaterThan(MonsterDeathPose.EndTiltRadians * 2f);
        scale.Y.Should().BeGreaterThan(0.85f);
    }

    [Theory]
    [InlineData(MonsterDeathStyle.Splat)]
    [InlineData(MonsterDeathStyle.Dissolve)]
    [InlineData(MonsterDeathStyle.Topple)]
    public void Sample_EveryStyle_HoldsTheFlashThenFadesOut(MonsterDeathStyle style)
    {
        MonsterDeathPose.Sample(0.01f, style).HitFlash.Should().Be(1f);
        MonsterDeathPose.Sample(0.01f, style).Scale.Should().Be(Vector2.One, "the body holds still under the flash");
        MonsterDeathPose.Sample(DyingMonsterView.DeathDurationSeconds, style).Opacity.Should().Be(0f);
    }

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
