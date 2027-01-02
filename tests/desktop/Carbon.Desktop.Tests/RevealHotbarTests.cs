// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The hotbar does not give away what a reveal is about to show.</summary>
public sealed class RevealHotbarTests
{
    private const uint Gem = 12;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuietedGain_ShowsNoCount_BeforeOrAfterTheBarSawIt(bool seenFirst)
    {
        SlotReactions reactions = new();
        Look(reactions, 0f, 0);
        Look(reactions, SlotReactions.ArmSeconds + 0.1f, 0);
        if (seenFirst)
        {
            Look(reactions, 2f, 4);
        }

        reactions.Quiet(Gem, 4);
        Look(reactions, 2.01f, 4);

        reactions.TryGain(1, reduceMotion: false, out _, out _, out _).Should().BeFalse();

        Look(reactions, 3f, 5);
        reactions.TryGain(1, reduceMotion: false, out int amount, out _, out _).Should().BeTrue("the next gain is told");
        amount.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APickupOfTheSameItem_StillPops_BesideAQuietedGain(bool seenFirst)
    {
        SlotReactions reactions = new();
        Look(reactions, 0f, 0);
        Look(reactions, SlotReactions.ArmSeconds + 0.1f, 0);
        if (seenFirst)
        {
            Look(reactions, 2f, 5);
        }

        reactions.Quiet(Gem, 4);
        Look(reactions, 2.01f, 5);

        reactions.TryGain(1, reduceMotion: false, out int amount, out _, out _).Should().BeTrue();
        amount.Should().Be(1);
    }

    private static void Look(SlotReactions reactions, float time, int gems)
    {
        uint[] ids = new uint[SlotReactions.HotbarSlots];
        int[] counts = new int[SlotReactions.HotbarSlots];
        if (gems > 0)
        {
            ids[1] = Gem;
            counts[1] = gems;
        }

        reactions.Step(time);
        reactions.ObserveHotbar(ids, counts, selected: 0);
    }
}
