// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The signs on a body come and go over a moment.</summary>
public sealed class BodySignTests
{
    private const float Frame = 0.025f;

    [Fact]
    public void A_sign_on_a_body_grows_in_and_leaves()
    {
        BodySigns signs = new();

        SignLevels At(ActorVisualEffectMask effects)
        {
            signs.Advance(Frame);
            return signs.Of(7UL, effects);
        }

        At(ActorVisualEffectMask.Stunned).Stunned.Should().BeApproximately(0.25f, 0.001f, "it starts as a bud");
        for (int i = 0; i < 3; i++)
        {
            _ = At(ActorVisualEffectMask.Stunned);
        }

        At(ActorVisualEffectMask.Stunned).Stunned.Should().Be(1f, "whole after a tenth of a second");

        SignLevels leaving = At(0);
        leaving.Stunned.Should().BeApproximately(1f - (Frame / BodySigns.LeaveSeconds), 0.001f);
        leaving.Shown.Should().Be(ActorVisualEffectMask.Stunned);
        for (int i = 0; i < 8; i++)
        {
            leaving = At(0);
        }

        leaving.Shown.Should().Be(0, "gone after a fifth of a second");
    }

    [Fact]
    public void A_body_that_was_out_of_sight_starts_its_signs_afresh()
    {
        BodySigns signs = new();
        signs.Advance(1f);
        signs.Of(7UL, ActorVisualEffectMask.Burning).Burning.Should().Be(1f);

        signs.Advance(Frame);
        signs.Advance(Frame);

        signs.Of(7UL, ActorVisualEffectMask.Burning).Burning.Should().BeLessThan(1f);
    }
}
