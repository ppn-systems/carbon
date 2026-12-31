// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Vault;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The key hint offers a thing exactly as far as the server answers a press at it.</summary>
public sealed class ThingReachHintTests
{
    private const int Tx = 10;
    private const int Ty = 10;

    [Theory]
    [InlineData(StructureKind.BountyBoard, InteractionKind.BountyBoard)]
    [InlineData(StructureKind.Waystone, InteractionKind.Waystone)]
    [InlineData(StructureKind.AirshipBalloon, InteractionKind.Portal)]
    [InlineData(StructureKind.CaveEntrance, InteractionKind.EnterCave)]
    [InlineData(StructureKind.CaveExit, InteractionKind.ExitCave)]
    public void Refresh_StructureServedWithinFourAndAHalfTiles_IsOfferedNoFarther(StructureKind structure, InteractionKind offered)
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Buildings.ForcePlaceStructure(Tx, Ty, structure);

        OfferedAt(session, Centre(tile) + new Vector2(4.5f * tile, 0f)).Should().Be(offered);
        OfferedAt(session, Centre(tile) + new Vector2((4.5f * tile) + 1f, 0f)).Should().Be(InteractionKind.None);
    }

    [Theory]
    [InlineData(3, 3, InteractionKind.Mailbox)]
    [InlineData(-3, 0, InteractionKind.Mailbox)]
    [InlineData(4, 0, InteractionKind.None)]
    [InlineData(0, -4, InteractionKind.None)]
    public void Refresh_Mailbox_IsOfferedWithinThreeTilesOnEitherAxis(int dx, int dy, InteractionKind expected)
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Buildings.ForcePlaceStructure(Tx, Ty, StructureKind.Mailbox);

        OfferedAt(session, Centre(tile) + new Vector2(dx * tile, dy * tile)).Should().Be(expected);
    }

    [Theory]
    [InlineData(StructureKind.WoodChest, InteractionKind.Chest)]
    [InlineData(StructureKind.CryptChest, InteractionKind.Chest)]
    [InlineData(StructureKind.MinerCache, InteractionKind.Chest)]
    [InlineData(StructureKind.OldChest, InteractionKind.Chest)]
    [InlineData(StructureKind.Furnace, InteractionKind.Furnace)]
    public void Refresh_BoxOrFurnace_IsOfferedWithinThreeAndAHalfTiles(StructureKind structure, InteractionKind offered)
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Buildings.ForcePlaceStructure(Tx, Ty, structure);

        OfferedAt(session, Centre(tile) + new Vector2(3.5f * tile, 0f)).Should().Be(offered);
        OfferedAt(session, Centre(tile) + new Vector2((3.5f * tile) + 1f, 0f)).Should().Be(InteractionKind.None);
    }

    [Theory]
    [InlineData(5, 5, InteractionKind.Forge)]
    [InlineData(6, 0, InteractionKind.None)]
    [InlineData(0, -6, InteractionKind.None)]
    public void Refresh_Station_IsOfferedWithinFiveTilesOnEitherAxis(int dx, int dy, InteractionKind expected)
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Buildings.ForcePlaceStructure(Tx, Ty, StructureKind.ForgeAnvil);

        OfferedAt(session, Centre(tile) + new Vector2(dx * tile, dy * tile)).Should().Be(expected);
    }

    [Theory]
    [InlineData("skyhaven", 0, InteractionKind.GuildVault)]
    [InlineData("skyhaven", 1, InteractionKind.Chest)]
    [InlineData("overworld", 0, InteractionKind.Chest)]
    public async Task Refresh_TheChestOnTheGuildsTile_IsTheVaultOnlyInItsWorld(string worldId, int besideIt, InteractionKind expected)
    {
        (int x, int y) = GuildVaultSite.Tile;
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.Buildings.ForcePlaceStructure(x + besideIt, y, StructureKind.WoodChest);
        SubstituteWorldSession session = new() { WorldId = worldId };
        await using (session.ConfigureAwait(true))
        {
            session.Inner.IsReady.Returns(true);
            session.Inner.ChunkWorld.Returns(world);
            session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2((x + besideIt + 0.5f) * world.TileSize, (y + 0.5f) * world.TileSize));
            session.Inner.RemoteEntities.Returns([]);

            Interactions.Controller(session).Refresh().Kind.Should().Be(expected);
        }
    }

    [Fact]
    public void Refresh_Shrine_IsOfferedWithinThePlacementReach()
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        chunk!.Props.Add(MapProp.Create(
            MapPropKind.AncientShrine,
            new PropSite((Tx, Ty), Centre(tile)),
            24f,
            isSolid: false,
            new PropColors(Primary: 0x818CF8FFu, Secondary: 0x4338CAFFu),
            1f));

        OfferedAt(session, Centre(tile) - new Vector2(4f * tile, 0f)).Should().Be(InteractionKind.Shrine);
        OfferedAt(session, Centre(tile) - new Vector2((4f * tile) + 1f, 0f)).Should().Be(InteractionKind.None);
    }

    // The server sends the empty list when the day turns; until then the list is what holds, whatever the PC clock says.
    [Fact]
    public void Refresh_ShrineInTheServersList_IsNotOfferedWhateverTheClockSays()
    {
        (RecordingWorldSession session, float tile) = NewWorld();
        session.ChunkWorld.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        chunk!.Props.Add(MapProp.Create(
            MapPropKind.AncientShrine,
            new PropSite((Tx, Ty), Centre(tile)),
            24f,
            isSolid: false,
            new PropColors(Primary: 0x818CF8FFu, Secondary: 0x4338CAFFu),
            1f));
        session.Shrines = new ShrineView([new ShrineTileWire { TileX = Tx, TileY = Ty }]);

        OfferedAt(session, Centre(tile) - new Vector2(2f * tile, 0f)).Should().Be(InteractionKind.None);
    }

    private static InteractionKind OfferedAt(RecordingWorldSession session, Vector2 player)
    {
        session.PlayerPosition = player;
        return Interactions.Controller(session).Refresh().Kind;
    }

    private static Vector2 Centre(float tile) => new((Tx + 0.5f) * tile, (Ty + 0.5f) * tile);

    private static (RecordingWorldSession Session, float TileSize) NewWorld()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        return (new RecordingWorldSession { World = world }, world.TileSize);
    }
}
