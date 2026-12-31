// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Status.Targeting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How the boss bar and the target card enter, change phase and leave.</summary>
public sealed class BossBarMotionTests
{
    private const ulong Boss = 7UL;

    [Fact]
    public void Enter_DropsFromAbove_AndFillsFromNothing()
    {
        BossBarMotion motion = new();

        motion.Step(0.016f, shown: true, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.OffsetY.Should().Be(-BossBarMotion.SlideInPixels);
        motion.FillScale.Should().Be(0f);

        motion.Step(BossBarMotion.EnterSeconds, shown: true, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.OffsetY.Should().Be(0f);
        motion.Opacity.Should().Be(1f);
        motion.FillScale.Should().BeInRange(0.01f, 0.99f, "the fill takes longer than the drop");

        motion.Step(BossBarMotion.FillSeconds, shown: true, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.FillScale.Should().Be(1f);
    }

    [Fact]
    public void ReduceMotion_OnlyFades()
    {
        BossBarMotion motion = new();

        motion.Step(0.016f, shown: true, Boss, 1, reduceMotion: true, reduceFlashes: false);
        motion.Step(0.03f, shown: true, Boss, 1, reduceMotion: true, reduceFlashes: false);

        motion.OffsetY.Should().Be(0f);
        motion.FillScale.Should().Be(1f);
        motion.Opacity.Should().BeInRange(0.01f, 0.99f);
    }

    [Theory]
    [InlineData(false, 255)]
    [InlineData(true, 178)]
    public void PhaseChange_Flashes_ThenEasesToTheNewColour(bool reduceFlashes, byte red)
    {
        BossBarMotion motion = new();
        motion.Step(0.016f, shown: true, Boss, 1, reduceMotion: false, reduceFlashes);
        motion.Step(1f, shown: true, Boss, 1, reduceMotion: false, reduceFlashes);

        motion.Step(0.016f, shown: true, Boss, 2, reduceMotion: false, reduceFlashes);
        motion.Color.R.Should().BeCloseTo(red, 2);

        motion.Step(BossBarMotion.FlashSeconds + BossBarMotion.ColorSeconds, shown: true, Boss, 2, reduceMotion: false, reduceFlashes);
        motion.Color.Should().Be(BossHealthBarWidget.PhaseColor(2));
    }

    [Fact]
    public void Leave_FadesOut_AndIsGone()
    {
        BossBarMotion motion = new();
        motion.IsVisible.Should().BeFalse();
        motion.Step(0.016f, shown: true, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.Step(1f, shown: true, Boss, 1, reduceMotion: false, reduceFlashes: false);

        motion.Step(0.016f, shown: false, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.IsVisible.Should().BeTrue();
        motion.Step(BossBarMotion.LeaveSeconds * 0.5f, shown: false, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.Opacity.Should().BeInRange(0.01f, 0.99f);

        motion.Step(BossBarMotion.LeaveSeconds, shown: false, Boss, 1, reduceMotion: false, reduceFlashes: false);
        motion.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void TargetCard_FadesInAndOut_In150Milliseconds()
    {
        TargetPlateFade fade = new();

        fade.Step(TargetPlateFade.Seconds * 0.5f, shown: true);
        fade.Opacity.Should().BeApproximately(0.5f, 0.001f);
        fade.Step(1f, shown: true);
        fade.Opacity.Should().Be(1f);
        fade.Step(TargetPlateFade.Seconds, shown: false);
        fade.Opacity.Should().Be(0f);
        TargetPlateFade.Seconds.Should().Be(0.15f);
    }
}
