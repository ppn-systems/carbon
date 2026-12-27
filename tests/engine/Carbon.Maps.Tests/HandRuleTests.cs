// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-174: what a hand reaches. Each row holds what the old code answered and what is wanted: <c>walk</c> is the old
/// station reach (walls and doors), <c>sight</c> the server's line for doors and drops (also furniture). Distance alone
/// granted every row.
/// </summary>
public sealed class HandRuleTests
{
    public static TheoryData<string, bool> Cases => new()
    {
        //                               wanted    // walk  sight
        { "open", true },                          // yes   yes
        { "wall", false },                         // no    no
        { "corner of two walls", false },          // no    yes (tile), no (point)
        { "corner of one wall", true },            // yes   yes
        { "closed door", false },                  // no    no
        { "open door", false },                    // no    yes
        { "two open doors, in the first", true },  // yes   yes
        { "behind rock", false },                  // yes   no
        { "on a ledge", false },                   // yes   no
        { "below a ledge", false },                // yes   no
        { "on the ledge, beside it", true },       // yes   yes
        { "over a cut corner", true },             // yes   yes
        { "from the cut half of a tile", true },
        { "from the upper half of a cut tile", false },
        { "across a deck", true },                 // no    yes
        { "beside a deck", true },                 // yes   yes
        { "behind a table", true },                // yes   no
        { "behind a trunk", true },                // yes   no
        { "behind a boulder", true },              // yes   no
        { "across water", true },                  // yes   yes
        { "on a tile of rock", true },             // yes   yes (tile), no (point)
        { "in a wall", true },                     // no    yes (tile), no (point)
        { "its own tile is a step up", false },    // yes   yes (tile), no (point)
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReachesTile_WhatStandsBetween_DecidesTheAnswer(string name, bool wanted)
    {
        (ChunkWorld2D world, Vector2 from, int x, int y) = HandCases.Build(name);

        world.Hand.ReachesTile(from, x, y, InteractionReach.Station).Should().Be(wanted);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReachesPoint_WhatStandsBetween_DecidesTheAnswer(string name, bool wanted)
    {
        (ChunkWorld2D world, Vector2 from, int x, int y) = HandCases.Build(name);

        // Who stands on a cut tile stands in its low half; the middle of it is the ledge.
        Vector2 point = HandGround.Centre(x, y) + new Vector2(name == "over a cut corner" ? 6f : 0f);

        world.Hand.ReachesPoint(from, point, InteractionReach.TalkPx).Should().Be(wanted);
    }

    [Theory]
    [InlineData((byte)1, true)]
    [InlineData((byte)2, false)]
    public void ReachesTile_CryptChestOnAnotherLevel_ForgivesOneStepAndNoMore(byte level, bool wanted)
    {
        ChunkWorld2D world = HandGround.Plain().Ledge(4).With(StructureKind.CryptChest, (5, 8));
        for (int y = 0; y <= 16; y++)
        {
            for (int x = 4; x <= 16; x++)
            {
                world.Lay(x, y, level);
            }
        }

        world.Hand.ReachesTile(HandGround.Centre(3, 8), 5, 8, InteractionReach.Station).Should().Be(wanted);
    }

    [Fact]
    public void Reaches_OwnTile_WhateverStandsOnIt()
    {
        ChunkWorld2D world = HandGround.Plain().With(StructureKind.StoneWall, (5, 8));

        world.Hand.ReachesTile(HandGround.Centre(5, 8), 5, 8, InteractionReach.Station).Should().BeTrue();
        world.Hand.ReachesPoint(HandGround.Centre(5, 8), HandGround.Centre(5, 8), InteractionReach.PickupPx).Should().BeTrue();
    }

    [Theory]
    [InlineData(5, 0, true)]
    [InlineData(-5, 5, true)]
    [InlineData(6, 0, false)]
    [InlineData(0, -6, false)]
    public void TryFindPiece_StationTilesAway_CountsWithinTheReach(int dx, int dy, bool expected)
    {
        ChunkWorld2D world = HandGround.Plain().With(StructureKind.ForgeAnvil, (8 + dx, 8 + dy));

        world.Hand.TryFindPiece(
            HandGround.Centre(8, 8), StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, InteractionReach.Station, out _, out _)
            .Should().Be(expected);
    }

    [Fact]
    public void TryFindPiece_TwoInReach_FindsTheNearestThatStands()
    {
        ChunkWorld2D world = HandGround.Plain().With(StructureKind.Campfire, (9, 8)).With(StructureKind.Stove, (11, 8));
        world.Buildings.ApplyDamage(9, 8, float.MaxValue, out _);

        world.Hand.TryFindPiece(
            HandGround.Centre(8, 8), StructureKind.Stove, StructureKind.Campfire, InteractionReach.Station, out int x, out int y)
            .Should().BeTrue();
        (x, y).Should().Be((11, 8));
    }

    [Fact]
    public void ReachesBeside_PieceBehindAWallNextToTheNamedTile_IsRefused()
    {
        ChunkWorld2D world = HandGround.Plain()
            .With(StructureKind.BountyBoard, (6, 8))
            .With(StructureKind.StoneWall, (4, 7), (4, 8), (4, 9));
        ThingReach reach = InteractionReach.Of(StructureKind.BountyBoard);

        world.Hand.ReachesBeside(HandGround.Centre(2, 8), 5, 8, StructureKind.BountyBoard, reach).Should().BeFalse();
        world.Hand.ReachesBeside(HandGround.Centre(5, 8), 5, 8, StructureKind.BountyBoard, reach).Should().BeTrue();
    }

    [Fact]
    public void Reaches_InAMeasuredWindow_AllocatesNothing()
    {
        ChunkWorld2D world = HandGround.Plain().With(StructureKind.ForgeAnvil, (11, 10)).With(StructureKind.StoneWall, (9, 3));
        HandRule hand = world.Hand;
        Vector2 from = HandGround.Centre(8, 8);

        AllocationResult result = AllocationProbe.Measure(
            iterations: 256,
            warmupIterations: 256,
            _ =>
            {
                hand.TryFindPiece(from, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, InteractionReach.Station, out int _, out int _);
                hand.ReachesPoint(from, HandGround.Centre(11, 5), InteractionReach.TalkPx);
            });

        result.Bytes.Should().Be(0, result.ToString());
    }

    [Fact]
    public void Reach_IsFiveTilesAnd175Px()
    {
        InteractionReach.Station.Should().Be(new ThingReach(5f, ReachMeasure.TileSquare));
        InteractionReach.TalkPx.Should().Be(175f);
        InteractionReach.PickupPx.Should().Be(84f);
    }
}
