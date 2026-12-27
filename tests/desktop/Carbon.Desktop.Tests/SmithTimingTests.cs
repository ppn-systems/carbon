// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Rendering.Effects;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The beat of the smithy: three blows of 0.3 s, then 1.6 s of forge outcome or 1.2 s of repair answer.</summary>
public sealed class SmithTimingTests
{
    private const float Frame = 0.05f;

    [Fact]
    public void Update_ForgeWaiting_StrikesOnceEveryPeriodAndStartsOutcomeAtTheThirdBeat()
    {
        ForgeEnhancementVfx vfx = new();
        List<(int Frame, ForgeSfxCue Cue)> cues = [];
        int frame = 0;
        vfx.SfxCue += cue => cues.Add((frame, cue));
        vfx.Update(0f, 0, EnhancementOutcome.None);
        vfx.BeginCharge();

        for (frame = 1; frame <= 18; frame++)
        {
            vfx.Update(Frame, frame >= 2 ? 1u : 0u, EnhancementOutcome.Success);
        }

        // 0.05 s frames: a blow as each 0.3 s passes (float sums may land one frame late), then the outcome's own blow.
        cues.ConvertAll(static c => c.Cue).Should().Equal(
            ForgeSfxCue.ChargeStart, ForgeSfxCue.HammerStrike, ForgeSfxCue.HammerStrike, ForgeSfxCue.HammerStrike,
            ForgeSfxCue.HammerStrike, ForgeSfxCue.SuccessChime);
        cues[1].Frame.Should().BeInRange(6, 7);
        cues[2].Frame.Should().BeInRange(12, 13);
        cues[^1].Frame.Should().BeInRange(18, 19);
        vfx.PlayingOutcome.Should().Be(EnhancementOutcome.Success);
    }

    [Theory]
    [InlineData(1.55f, true)]
    [InlineData(1.65f, false)]
    public void Update_ForgeOutcome_LastsOneAndSixTenthsOfASecond(float seconds, bool active)
    {
        ForgeEnhancementVfx vfx = new();
        vfx.Update(0f, 0, EnhancementOutcome.None);
        vfx.Update(0f, 1, EnhancementOutcome.NoChange);

        vfx.Update(seconds, 1, EnhancementOutcome.NoChange);

        vfx.IsActive.Should().Be(active);
    }

    [Theory]
    [InlineData(1.15f, true)]
    [InlineData(1.25f, false)]
    public void Update_RepairAnswer_LastsOneAndTwoTenthsOfASecond(float seconds, bool active)
    {
        RepairVfx vfx = new();
        vfx.Update(0f, 0, lastSucceeded: false);
        vfx.Begin(0.2f, 1f);
        vfx.Update(RepairVfx.WorkDuration, 0, lastSucceeded: false);
        vfx.Update(0f, 1, lastSucceeded: true);

        vfx.Update(seconds, 1, lastSucceeded: true);

        vfx.IsActive.Should().Be(active);
    }
}
