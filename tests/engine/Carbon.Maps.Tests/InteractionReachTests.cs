// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The table of reaches the server checks and the client's hint reads.</summary>
public sealed class InteractionReachTests
{
    private const float TileSize = 32f;

    [Theory]
    [InlineData(StructureKind.BountyBoard, 4.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.Waystone, 4.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.AirshipBalloon, 4.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.CaveEntrance, 4.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.CaveExit, 4.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.Mailbox, 3f, ReachMeasure.TileSquare)]
    public void Of_Structure_AnswersTheServersDistance(StructureKind structure, float tiles, ReachMeasure measure) =>
        InteractionReach.Of(structure).Should().Be(new ThingReach(tiles, measure));

    [Theory]
    [InlineData(StructureKind.WoodDoor, 2.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.StoneDoor, 2.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.MetalDoor, 2.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.WoodChest, 3.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.CryptChest, 3.5f, ReachMeasure.ToTileCentre)]
    [InlineData(StructureKind.Furnace, 3.5f, ReachMeasure.ToTileCentre)]
    public void Of_DoorOrBox_AnswersTheKeyHintsDistance(StructureKind structure, float tiles, ReachMeasure measure) =>
        InteractionReach.Of(structure).Should().Be(new ThingReach(tiles, measure));

    [Fact]
    public void Of_Shrine_IsThePlacementReachToTheTileCentre() =>
        InteractionReach.Of(MapPropKind.AncientShrine, 4f).Should().Be(new ThingReach(4f, ReachMeasure.ToTileCentre));

    [Fact]
    public void Of_ThingWithoutAReach_Throws()
    {
        Action anvil = () => _ = InteractionReach.Of(StructureKind.ForgeAnvil);
        Action none = () => _ = InteractionReach.Of(MapPropKind.None, 4f);

        anvil.Should().Throw<ArgumentOutOfRangeException>();
        none.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(160f, 16f, true)] // 144 px from tile (0,0)'s centre, the edge
    [InlineData(160.5f, 16f, false)]
    public void Covers_ToTileCentre_IsAStraightLine(float x, float y, bool expected) =>
        new ThingReach(4.5f, ReachMeasure.ToTileCentre).Covers(new Vector2(x, y), TileSize, 0, 0).Should().Be(expected);

    [Theory]
    [InlineData(127f, 127f, true)] // tile (3,3)
    [InlineData(-96f, 16f, true)] // tile (-3,0)
    [InlineData(128f, 16f, false)] // tile (4,0)
    public void Covers_TileSquare_CountsTilesOnEitherAxis(float x, float y, bool expected) =>
        new ThingReach(3f, ReachMeasure.TileSquare).Covers(new Vector2(x, y), TileSize, 0, 0).Should().Be(expected);
}
