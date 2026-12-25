// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The timelines of the realm breakthrough banner and the death screen.</summary>
public sealed class BannerMotionTests
{
    [Fact]
    public void Banner_GrowsTheLine_OpensTheBand_ThenSettlesTheTitle()
    {
        RealmBannerMotion early = At(RealmBannerMotion.LineSeconds * 0.5f);
        early.Line.Should().BeInRange(0.01f, 0.99f);
        early.Open.Should().Be(0f);
        early.TitleOpacity.Should().Be(0f);
        early.Motes.Should().Be(-1f);

        RealmBannerMotion opening = At(RealmBannerMotion.LineSeconds + (RealmBannerMotion.OpenSeconds * 0.5f));
        opening.Line.Should().Be(1f);
        opening.Open.Should().BeInRange(0.01f, 0.99f);

        RealmBannerMotion standing = At(1f);
        standing.Open.Should().Be(1f);
        standing.TitleOpacity.Should().Be(1f);
        standing.TitleOffsetY.Should().Be(0f);
        standing.Motes.Should().BeInRange(0f, 1f);
        At(2f).Motes.Should().Be(-1f, "the motes rise for 1.2 seconds");
    }

    [Fact]
    public void Banner_ClosesInItsLast300Milliseconds()
    {
        RealmBannerMotion closing = new(3.85f, RealmBannerMotion.CloseSeconds * 0.5f, Held: false, ReduceMotion: false);

        closing.Open.Should().BeInRange(0.01f, 0.99f);
        closing.Opacity.Should().BeInRange(0.01f, 0.99f);
        new RealmBannerMotion(4f, 0f, Held: false, ReduceMotion: false).Opacity.Should().Be(0f);
    }

    [Fact]
    public void Banner_WithReduceMotion_OnlyFades()
    {
        RealmBannerMotion motion = new(RealmBannerMotion.LineSeconds * 0.5f, 3.9f, Held: false, ReduceMotion: true);

        motion.Line.Should().Be(1f);
        motion.Open.Should().Be(1f);
        motion.TitleOffsetY.Should().Be(0f);
        new RealmBannerMotion(0.5f, 3.5f, Held: false, ReduceMotion: true).Motes.Should().Be(-1f, "no motes rise at a time they would");
        motion.Opacity.Should().BeInRange(0.01f, 0.99f);
    }

    [Fact]
    public void Death_VeilFadesIn_TitleSettlesAfterIt_AndALaterDeathStartsOver()
    {
        DeathMotion motion = new();

        motion.Step(DeathMotion.TitleDelay, dead: true);
        motion.VeilOpacity.Should().BeApproximately(0.5f, 0.001f);
        motion.TitleOpacity.Should().Be(0f);
        motion.TitleOffsetY.Should().Be(-DeathMotion.TitleRisePixels);

        motion.Step(1f, dead: true);
        motion.VeilOpacity.Should().Be(1f);
        motion.TitleOpacity.Should().Be(1f);
        motion.TitleOffsetY.Should().Be(0f);

        motion.Step(0.016f, dead: false);
        motion.VeilOpacity.Should().Be(0f);
    }

    [Fact]
    public void Death_WithReduceMotion_TitleStaysInPlace()
    {
        DeathMotion motion = new() { ReduceMotion = true };

        motion.Step(DeathMotion.TitleDelay + 0.05f, dead: true);

        motion.TitleOffsetY.Should().Be(0f);
        motion.TitleOpacity.Should().BeInRange(0.01f, 0.99f);
    }

    private static RealmBannerMotion At(float age) => new(age, 4f - age, Held: false, ReduceMotion: false);
}
