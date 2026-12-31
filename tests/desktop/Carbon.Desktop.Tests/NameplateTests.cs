// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Plates over the world (prompt 148): no two shown ones overlap, and each actor shows what the table says.</summary>
public sealed class NameplateTests
{
    [Fact]
    public void Solve_ACrowd_NeverShowsTwoOverlappingPlates()
    {
        NameplatePlacement placement = new();
        for (int i = 0; i < 150; i++)
        {
            // Deterministic scatter inside a space far too small for all of them.
            RectangleF rect = new(i * 37 % 160, i * 53 % 90, 60f + (i % 3 * 10f), 18f);
            _ = placement.Add(in rect, rect.Y + 40f, (PlatePriority)(i % 3), i, PlateSeat.None);
        }

        Solve(placement);

        placement.Count.Should().Be(NameplatePlacement.Capacity).And.Be(128);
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
    public void Solve_PlatesOnOneSpot_TakeThePlacesInOrderAndHideTheLast()
    {
        NameplatePlacement placement = new();
        RectangleF rect = new(0f, 100f, 50f, 20f);
        int[] slots = new int[5];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = placement.Add(in rect, 130f, PlatePriority.Near, i, PlateSeat.None);
        }

        Solve(placement);

        placement.RectOf(slots[0]).Should().Be(rect);
        placement.RectOf(slots[1]).Y.Should().Be(76f, "one row up, with its air");
        placement.RectOf(slots[2]).Y.Should().Be(52f, "two rows up");
        placement.RectOf(slots[3]).Y.Should().Be(134f, "beside its own place it would hit the first, so below the feet");
        placement.IsShown(slots[4]).Should().BeFalse("no place is left");
    }

    [Fact]
    public void Add_WhenFull_TheTargetStillGetsASlot()
    {
        NameplatePlacement placement = new();
        for (int i = 0; i < NameplatePlacement.Capacity; i++)
        {
            RectangleF rect = new(i * 100f, 0f, 50f, 20f);
            _ = placement.Add(in rect, 30f, PlatePriority.Near, i, PlateSeat.None);
        }

        RectangleF extra = new(-500f, 0f, 50f, 20f);
        placement.Add(in extra, 30f, PlatePriority.Near, 1000f, PlateSeat.None).Should().Be(-1, "it is farther than every plate held");
        placement.Add(in extra, 30f, PlatePriority.Target, 1000f, PlateSeat.None).Should().Be(127, "it takes the slot of the farthest one");
    }

    [Fact]
    public void Placing_64_plates_allocates_nothing()
    {
        NameplatePlacement placement = new();
        NameplateMemories memories = new();
        LootLabelStack heaps = new();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, frame =>
        {
            memories.BeginFrame();
            placement.Clear(OverlayScale.One);
            OverlayReserve reserve = default;
            reserve.Add(new RectangleF(60f, 30f, 24f, 30f));
            heaps.Clear(OverlayScale.One);
            for (int i = 0; i < 80; i++)
            {
                RectangleF rect = new(i * 37 % 160, i * 53 % 90, 60f, 18f);
                _ = placement.Add(in rect, rect.Y + 40f, PlatePriority.Near, i, memories.SeatOf((ulong)i), owner: (ulong)i);
                placement.AddFace((ulong)i, rect with { Width = 22f });
                heaps.Add(i, new Vector2(i * 31 % 400, i % 3), new Vector2(i * 31 % 400, 60f), 60f, i % 4);
            }

            heaps.Solve();
            for (int h = 0; h < heaps.Heaps.Length; h++)
            {
                _ = placement.Add(heaps.Heaps[h].Block, heaps.Heaps[h].Feet, PlatePriority.Loot, h, PlateSeat.None);
            }

            placement.Solve(in reserve, 0.016f);
            for (int i = 0; i < placement.Count; i++)
            {
                _ = memories.Attacking((ulong)i, i % 2 == 0, 0.016f);
                if (placement.IsShown(i))
                {
                    _ = memories.Move((ulong)i, placement.SeatOf(i), new Vector2(frame % 3, 0f), 0.016f, reduceMotion: false);
                }

                _ = memories.Step((ulong)i, wanted: true, placement.IsShown(i), 0.016f);
            }

            for (int h = 0; h < heaps.Heaps.Length; h++)
            {
                heaps.Settle(h, new Vector2(1f, 0f), shown: h % 2 == 0);
            }
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    // kind, rank, distance, target, hurt, attacked lately: what stands over the head.
    [Theory]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 100f, false, false, false, "")]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 100f, false, true, false, "bar:Small")]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 100f, false, false, true, "name bar:Named")]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 500f, true, false, false, "level name bar:Target")]
    [InlineData(EntityKind.Monster, MonsterRank.Veteran, 100f, false, false, false, "diamonds:1")]
    [InlineData(EntityKind.Monster, MonsterRank.Veteran, 100f, false, true, false, "name bar:Named diamonds:1")]
    [InlineData(EntityKind.Monster, MonsterRank.Veteran, 100f, false, false, true, "name bar:Named diamonds:1")]
    [InlineData(EntityKind.Monster, MonsterRank.Elite, 300f, false, false, false, "name diamonds:2")]
    [InlineData(EntityKind.Monster, MonsterRank.Elite, 300f, false, true, false, "name bar:Named diamonds:2")]
    [InlineData(EntityKind.Monster, MonsterRank.Boss, 300f, false, false, false, "name diamonds:3")]
    [InlineData(EntityKind.Monster, MonsterRank.Boss, 300f, true, false, false, "level name bar:Target diamonds:3 Display")]
    [InlineData(EntityKind.Monster, MonsterRank.Boss, 400f, false, false, false, "")]
    [InlineData(EntityKind.Player, MonsterRank.Normal, 300f, false, false, false, "name")]
    [InlineData(EntityKind.Player, MonsterRank.Normal, 300f, false, true, false, "name bar:Named")]
    [InlineData(EntityKind.Player, MonsterRank.Normal, 100f, false, false, false, "title name")]
    [InlineData(EntityKind.Player, MonsterRank.Normal, 300f, true, false, false, "title name bar:Named")]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 300f, false, false, false, "Caption")]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 300f, false, true, false, "bar:Named Caption")]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 100f, false, false, false, "name Caption")]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 100f, true, false, false, "name bar:Named Caption")]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 300f, false, false, false, "")]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 100f, false, false, false, "name")]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 300f, true, false, false, "name")]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 300f, false, false, false, "goal", true)]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 100f, false, false, false, "name goal", true)]
    [InlineData(EntityKind.Npc, MonsterRank.Normal, 400f, false, false, false, "", true)]
    public void The_table_says_what_each_actor_shows(
        EntityKind kind, MonsterRank rank, float distance, bool target, bool hurt, bool attacked, string shown,
        bool goal = false)
    {
        PlateSubject subject = new(kind, rank, distance * distance, target, hurt, attacked, goal);

        Words(PlateRule.For(in subject)).Should().Be(shown);
    }

    [Theory]
    [InlineData(100f, true, true)]
    [InlineData(100f, false, false)]
    [InlineData(400f, true, false)]
    public void The_table_offers_the_forge_of_a_smith_in_reach_whose_name_shows(float distance, bool smith, bool forge)
    {
        PlateSubject subject = new(EntityKind.Npc, MonsterRank.Normal, distance * distance, false, false, false, IsSmithInReach: smith);

        PlateRule.For(in subject).Forge.Should().Be(forge);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void The_table_shows_the_hero_at_rest_only(bool inFight, bool shown) => PlateRule.ShowsHero(inFight).Should().Be(shown);

    private static string Words(PlateContent shows)
    {
        List<string> words = [];
        if (shows.TitleRow)
        {
            words.Add("title");
        }

        if (shows.Level)
        {
            words.Add("level");
        }

        if (shows.Name)
        {
            words.Add("name");
        }

        if (shows.Bar != PlateBar.None)
        {
            words.Add("bar:" + shows.Bar);
        }

        if (shows.Diamonds > 0)
        {
            words.Add("diamonds:" + shows.Diamonds);
        }

        if (shows.Face != PlateFace.Ui)
        {
            words.Add(shows.Face.ToString());
        }

        if (shows.Goal)
        {
            words.Add("goal");
        }

        return string.Join(' ', words);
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
        NameplateMemories memories = new();
        memories.BeginFrame();
        memories.Step(1UL, wanted: true, hasPlace: true, 0.075f).Should().BeApproximately(0.5f, 1e-4f);
        memories.BeginFrame();
        memories.Step(1UL, wanted: true, hasPlace: true, 0.075f).Should().Be(1f);
        memories.BeginFrame();
        memories.Step(1UL, wanted: false, hasPlace: true, 0.075f).Should().BeApproximately(0.5f, 1e-4f);
        memories.BeginFrame();
        memories.Step(1UL, wanted: true, hasPlace: false, 0.075f).Should().Be(0f);
    }

    [Fact]
    public void Attacking_HoldsForAMoment_SoANameDoesNotBlink()
    {
        NameplateMemories memories = new();
        memories.BeginFrame();
        memories.Attacking(3UL, attacksNow: true, 0.016f).Should().BeTrue();
        memories.BeginFrame();
        memories.Attacking(3UL, attacksNow: false, 1.5f).Should().BeTrue();
        memories.BeginFrame();
        memories.Attacking(3UL, attacksNow: false, 0.6f).Should().BeFalse();
    }

    private static void Solve(NameplatePlacement placement)
    {
        OverlayReserve reserve = default;
        placement.Solve(in reserve, 0.016f);
    }

    private static bool Overlap(RectangleF a, RectangleF b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
}
