// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Plates over the world (prompt 148): no two shown ones overlap, and each actor gets the tier it earns.</summary>
public sealed class NameplateTests
{
    [Fact]
    public void Solve_ACrowd_NeverShowsTwoOverlappingPlates()
    {
        NameplatePlacement placement = new();
        for (int i = 0; i < 90; i++)
        {
            // Deterministic scatter inside a space far too small for all of them.
            RectangleF rect = new(i * 37 % 160, i * 53 % 90, 60f + (i % 3 * 10f), 18f);
            _ = placement.Add(in rect, (PlatePriority)(i % 3), i);
        }

        placement.Solve();

        placement.Count.Should().Be(NameplatePlacement.Capacity).And.Be(64);
        int shown = 0;
        for (int a = 0; a < placement.Count; a++)
        {
            if (!placement.IsShown(a))
            {
                continue;
            }

            shown++;
            for (int b = a + 1; b < placement.Count; b++)
            {
                if (placement.IsShown(b))
                {
                    Overlap(placement.RectOf(a), placement.RectOf(b)).Should().BeFalse($"plates {a} and {b} are both shown");
                }
            }
        }

        shown.Should().BeGreaterThan(5);
    }

    [Fact]
    public void Solve_FourOnOneSpot_MovesTwoUpByTheirHeightAndHidesTheFourth()
    {
        NameplatePlacement placement = new();
        RectangleF rect = new(0f, 100f, 50f, 20f);
        int farthest = placement.Add(in rect, PlatePriority.Other, 400f);
        int near = placement.Add(in rect, PlatePriority.Other, 100f);
        int player = placement.Add(in rect, PlatePriority.Player, 900f);
        int target = placement.Add(in rect, PlatePriority.Target, 1000f);

        placement.Solve();

        placement.RectOf(target).Y.Should().Be(100f, "the target comes first");
        placement.RectOf(player).Y.Should().Be(80f, "then players");
        placement.RectOf(near).Y.Should().Be(60f, "then the nearest");
        placement.IsShown(farthest).Should().BeFalse("a plate moves up at most twice");
    }

    [Fact]
    public void Add_WhenFull_TheTargetStillGetsASlot()
    {
        NameplatePlacement placement = new();
        for (int i = 0; i < NameplatePlacement.Capacity; i++)
        {
            RectangleF rect = new(i * 100f, 0f, 50f, 20f);
            _ = placement.Add(in rect, PlatePriority.Other, i);
        }

        RectangleF extra = new(-500f, 0f, 50f, 20f);
        placement.Add(in extra, PlatePriority.Other, 1000f).Should().Be(-1, "it is farther than every plate held");
        placement.Add(in extra, PlatePriority.Target, 1000f).Should().Be(63, "it takes the slot of the farthest one");
    }

    [Fact]
    public void Frame_PlacementAndFades_AllocateNothing()
    {
        NameplatePlacement placement = new();
        NameplateFades fades = new();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, frame =>
        {
            fades.BeginFrame();
            placement.Clear();
            for (int i = 0; i < 80; i++)
            {
                RectangleF rect = new(i * 37 % 160, i * 53 % 90, 60f, 18f);
                _ = placement.Add(in rect, PlatePriority.Other, i);
            }

            placement.Solve();
            for (int i = 0; i < placement.Count; i++)
            {
                _ = fades.Attacking((ulong)i, i % 2 == 0, 0.016f);
                _ = fades.Step((ulong)i, wanted: true, placement.IsShown(i), 0.016f);
            }
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    [Theory]
    [InlineData((byte)MonsterRank.Normal, false, false, false, (byte)NameplateTier.Pip)]
    [InlineData((byte)MonsterRank.Veteran, false, false, false, (byte)NameplateTier.Pip)]
    [InlineData((byte)MonsterRank.Normal, false, false, true, (byte)NameplateTier.SmallBar)]
    [InlineData((byte)MonsterRank.Normal, false, true, true, (byte)NameplateTier.Named)]
    [InlineData((byte)MonsterRank.Veteran, false, false, true, (byte)NameplateTier.Named)]
    [InlineData((byte)MonsterRank.Elite, false, false, false, (byte)NameplateTier.Named)]
    [InlineData((byte)MonsterRank.Boss, false, false, false, (byte)NameplateTier.Named)]
    [InlineData((byte)MonsterRank.Normal, true, false, false, (byte)NameplateTier.Full)]
    public void Tier_OfAMonster_FollowsTargetRankAttackAndHealth(byte rank, bool target, bool attacking, bool hurt, byte tier)
    {
        RemoteEntityView monster = new(7UL, EntityKind.Monster, "Slime", Vector2.Zero, Vector2.Zero, 7f, hurt ? 5f : 10f, 10f, Rank: (MonsterRank)rank);

        NameplateTiers.Of(in monster, target, attacking).Should().Be((NameplateTier)tier);
    }

    [Fact]
    public void Tier_OfAVillager_IsItsName()
    {
        RemoteEntityView villager = new(8UL, EntityKind.Npc, "Elder", Vector2.Zero, Vector2.Zero, 7f, 10f, 10f);

        NameplateTiers.Of(in villager, isTarget: true, isAttacking: false).Should().Be(NameplateTier.Tag);
    }

    [Theory]
    [InlineData(7, 152, 163, 180)]
    [InlineData(10, 236, 240, 245)]
    [InlineData(13, 251, 146, 60)]
    [InlineData(20, 240, 82, 82)]
    public void LevelColor_TellsStrengthAgainstTheHero(int level, byte r, byte g, byte b) =>
        NameplateStyle.LevelColor(level, heroLevel: 10).Should().Be(new ColorRgba(r, g, b, 255));

    [Fact]
    public void Fade_Takes150Milliseconds_AndALostPlaceIsGoneAtOnce()
    {
        NameplateFades fades = new();
        fades.BeginFrame();
        fades.Step(1UL, wanted: true, hasPlace: true, 0.075f).Should().BeApproximately(0.5f, 1e-4f);
        fades.BeginFrame();
        fades.Step(1UL, wanted: true, hasPlace: true, 0.075f).Should().Be(1f);
        fades.BeginFrame();
        fades.Step(1UL, wanted: false, hasPlace: true, 0.075f).Should().BeApproximately(0.5f, 1e-4f);
        fades.BeginFrame();
        fades.Step(1UL, wanted: true, hasPlace: false, 0.075f).Should().Be(0f);
    }

    [Fact]
    public void Attacking_HoldsForAMoment_SoANameDoesNotBlink()
    {
        NameplateFades fades = new();
        fades.BeginFrame();
        fades.Attacking(3UL, attacksNow: true, 0.016f).Should().BeTrue();
        fades.BeginFrame();
        fades.Attacking(3UL, attacksNow: false, 1.5f).Should().BeTrue();
        fades.BeginFrame();
        fades.Attacking(3UL, attacksNow: false, 0.6f).Should().BeFalse();
    }

    private static bool Overlap(RectangleF a, RectangleF b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
}
