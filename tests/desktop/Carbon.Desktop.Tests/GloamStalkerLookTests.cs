// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering.Rigs;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the player sees of the one that follows (ADR-231 D3, D6).</summary>
public sealed class GloamStalkerLookTests
{
    [Fact]
    public void BodyOpacity_BeyondTheLight_LeavesAlmostOnlyTheEyes()
    {
        NightEyes.BodyOpacity(60f, striking: false).Should().Be(1f);
        NightEyes.BodyOpacity(170f, striking: false).Should().BeLessThan(0.1f);
        NightEyes.BodyOpacity(170f, striking: true).Should().Be(1f, "the sign has to be seen");
    }

    [Fact]
    public void SlitEyes_CloseAndOpenSomewhereElse()
    {
        SlitBlink before = SlitBlink.At(1f);
        SlitBlink shut = SlitBlink.At(4.75f);
        SlitBlink after = SlitBlink.At(5.2f + 1f);

        before.Share.Should().Be(1f);
        shut.Share.Should().Be(0f);
        after.Share.Should().Be(1f);
        after.Shift.Should().NotBe(before.Shift);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shadow_LiesFlatThenIsGone_WhereItWasStruck(bool low)
    {
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(Carbon.Contracts.Entities.Presence.MonsterRank.Normal, low);

        MonsterDeathFrame lying = MonsterDeathPose.Sample(timeline.LandSeconds, MonsterDeathStyle.Shadow, in timeline, reduceMotion: false);
        MonsterDeathFrame gone = MonsterDeathPose.Sample(timeline.EndSeconds, MonsterDeathStyle.Shadow, in timeline, reduceMotion: false);

        lying.Scale.Y.Should().BeLessThan(0.3f);
        lying.Scale.X.Should().BeGreaterThan(1.2f);
        lying.Opacity.Should().Be(1f);
        lying.Falls.Should().BeFalse();
        gone.Opacity.Should().Be(0f);
    }
}
