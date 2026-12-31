// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Tracking;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>What hands do is heard at its contact, the hero's and another's (ADR-135, prompt 337 D3).</summary>
public sealed class ActSoundTests
{
    private const float Seconds = 1.2f;
    private const float Frame = 0.02f;

    [Theory]
    [InlineData(ActionAnimationKind.Till, "farm_till")]
    [InlineData(ActionAnimationKind.Sow, "farm_sow")]
    [InlineData(ActionAnimationKind.Pour, "farm_pour")]
    [InlineData(ActionAnimationKind.Pluck, "harvest_pick")]
    [InlineData(ActionAnimationKind.Hammer, "build_place")]
    [InlineData(ActionAnimationKind.ConsumeItem, "eat")]
    [InlineData(ActionAnimationKind.Drink, "drink")]
    public void An_act_is_heard_at_its_contact_own_and_anothers(ActionAnimationKind kind, string file)
    {
        foreach (bool own in (bool[])[true, false])
        {
            // Another's meal and drink are not heard at all.
            bool silent = !own && kind is ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink;
            SoundHarness harness = new();
            harness.World.Stance = harness.World.Stance with { Consumed = kind == ActionAnimationKind.Drink ? ConsumedSound.Drink : ConsumedSound.Meal };
            if (!own)
            {
                harness.Remotes.Add(SoundHarness.Player(9));
            }

            harness.Step(Frame);
            for (float elapsed = 0f; elapsed < Seconds; elapsed += Frame)
            {
                Act(harness, own, kind, Seconds, elapsed);
                harness.Step(Frame);

                int expected = !silent && elapsed / Seconds >= ActPicture.ContactFraction(kind) ? 1 : 0;
                harness.Sound.Count(file).Should().Be(expected, $"{(own ? "own" : "another's")} {kind} lands at its contact ({elapsed:F2} s)");
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_dig_is_heard_four_times(bool own)
    {
        const float Dig = 3f;
        SoundHarness harness = new();
        if (!own)
        {
            harness.Remotes.Add(SoundHarness.Player(9));
        }

        harness.Step(Frame);
        for (float elapsed = 0f; elapsed < Dig; elapsed += Frame)
        {
            Act(harness, own, ActionAnimationKind.Dig, Dig, elapsed);
            harness.Step(Frame);
            int strokes = (int)MathF.Floor((elapsed / Dig * 4f) - ActPicture.ContactFraction(ActionAnimationKind.Dig)) + 1;
            harness.Sound.Count("farm_till").Should().Be(Math.Clamp(strokes, 0, 4), $"the spade goes in once a stroke ({elapsed:F2} s)");
        }

        harness.Sound.Count("farm_till").Should().Be(4);
    }

    [Fact]
    public void A_sower_who_walks_is_heard()
    {
        SoundHarness harness = new();
        harness.Remotes.Add(SoundHarness.Player(9) with { Velocity = new Vector2(60f, 0f) });
        harness.Step(Frame);
        for (float elapsed = 0f; elapsed < Seconds; elapsed += Frame)
        {
            Act(harness, own: false, ActionAnimationKind.Sow, Seconds, elapsed);
            harness.Step(Frame);
        }

        harness.Sound.Count("farm_sow").Should().Be(1);

        // The hoe does not keep the legs: walking away ends the picture, and no sound comes of it.
        for (float elapsed = 0f; elapsed < Seconds; elapsed += Frame)
        {
            Act(harness, own: false, ActionAnimationKind.Till, Seconds, elapsed);
            harness.Step(Frame);
        }

        harness.Sound.Count("farm_till").Should().Be(0);
    }

    [Theory]
    [InlineData(ActionAnimationKind.Till)]
    [InlineData(ActionAnimationKind.Pour)]
    public void An_act_the_picture_hides_is_not_heard(ActionAnimationKind kind)
    {
        SoundHarness harness = new();
        harness.World.Stance = harness.World.Stance with { Aboard = true };
        harness.Step(Frame);
        for (float elapsed = 0f; elapsed < Seconds; elapsed += Frame)
        {
            Act(harness, own: true, kind, Seconds, elapsed);
            harness.Step(Frame);
        }

        harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void A_thing_picked_up_is_heard_once()
    {
        SoundHarness harness = new();
        harness.World.Purse = harness.World.Purse with { BagItems = 3, Level = 1 };
        harness.Step(Frame);
        for (float elapsed = 0f; elapsed < Seconds; elapsed += Frame)
        {
            harness.World.Stance = harness.World.Stance with
            {
                Action = new ActionState(ActionAnimationKind.Pluck, Seconds, Seconds - elapsed, Vector2.UnitX, 0U, 0, OnTile: false),
            };
            harness.Step(Frame);
        }

        harness.World.Purse = harness.World.Purse with { BagItems = 4 };
        harness.Step(Frame);

        harness.Sound.Started.Should().ContainSingle().Which.Should().StartWith("loot_item");
    }

    // The act as far gone as this, the hero's on their own or another player's.
    private static void Act(SoundHarness harness, bool own, ActionAnimationKind kind, float seconds, float elapsed)
    {
        if (own)
        {
            harness.World.Stance = harness.World.Stance with
            {
                Action = new ActionState(kind, seconds, seconds - elapsed, Vector2.UnitX, 0U, 0, OnTile: true),
            };
            return;
        }

        RemoteEntityView player = harness.Remotes[0];
        harness.Remotes[0] = player with { ActiveActionKind = kind, AttackAnimDuration = seconds, AttackAnimRemaining = seconds - elapsed };
    }
}
