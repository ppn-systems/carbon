// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.ItemCells;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the one moment of a window looks like under each setting.</summary>
public sealed class StageMomentTests
{
    private const float Start = 3f;
    private const float Length = 1.2f;

    private static ThingStageStyle Style(bool still = false, bool gentle = false, GraphicsQuality light = GraphicsQuality.High) =>
        new(light, light, still, gentle);

    private static StageMoment At(float age, ThingStageStyle style) => StageMoment.At(Start, Length, Start + age, in style, 1.3f);

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(Length + 0.01f)]
    [InlineData(10f)]
    public void OutsideItsTime_ThereIsNoMoment(float age) => At(age, Style()).Should().Be(StageMoment.None);

    [Fact]
    public void ItStartsLargeAndLit_AndSettles()
    {
        StageMoment first = At(0f, Style());
        StageMoment settled = At(0.6f, Style());

        first.Scale.Should().BeApproximately(1.3f, 0.001f);
        first.Light.Should().BeGreaterThan(0f);
        settled.Scale.Should().Be(1f);
        settled.Opacity.Should().Be(1f);
    }

    [Fact]
    public void ReduceMotion_LeavesOnlyTheFade()
    {
        StageMoment first = At(0.06f, Style(still: true));

        first.Scale.Should().Be(1f);
        first.Opacity.Should().BeInRange(0.01f, 0.99f);
    }

    [Fact]
    public void ReduceFlashes_GivesLessThanHalfTheLight_AndLowQualityNone()
    {
        At(0.05f, Style(gentle: true)).Light.Should().BeApproximately(At(0.05f, Style()).Light * 0.35f, 0.001f);
        At(0.05f, Style(light: GraphicsQuality.Low)).Light.Should().Be(0f);
    }
}
