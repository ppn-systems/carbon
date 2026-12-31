// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Behaviour tests for the map's news:
/// a real seeded <see cref="ChunkWorld2D"/>, the real item rules and the real localized warnings, with the session's
/// output lists observed directly.
/// </summary>
public sealed class MapNewsTests
{
    private const byte HotbarSlot = 0;

    private readonly SyncedItemCatalog _items = new();
    private readonly ChunkWorld2D _world;
    private readonly MapNewsBench _applier;

    private List<PropImpactEvent> Impacts => _applier.Feedback.PropImpacts;

    private List<CombatFeedbackEvent> Combat => _applier.Feedback.Combat;

    private List<HudNotice> Hud => _applier.Feedback.Notices;

    private InventoryContainer Held => _applier.Bag.Container;

    private IReadOnlyList<(int ChunkX, int ChunkY)> QueuedMaps => _applier.World.Changed.Maps;

    private IReadOnlyList<(int ChunkX, int ChunkY)> QueuedMeshes => _applier.World.Changed.Meshes;

    private IReadOnlyList<(int ChunkX, int ChunkY)> QueuedTiles => _applier.World.Changed.Tiles;

    public MapNewsTests()
    {
        _world = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        _world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        _applier = new MapNewsBench(_world);
    }

    [Fact]
    public void ApplyPropChanged_HitOnATree_MarksNothingDirty()
    {
        (int x, int y, MapProp tree) = this.FindTree();
        tree.HasCanopy.Should().BeTrue();

        this.ApplyProp(x, y, tree.Destructibility.CurrentDurability - 1f, isDestroyed: false);

        this.QueuedMaps.Should().BeEmpty("no mesh or map pixel draws a prop's durability");
    }

    [Fact]
    public void ApplyPropChanged_MineralDestroyed_MarksNothingDirty()
    {
        (int x, int y, _) = this.FindProp(PropCategory.Mineral, minTier: 0);

        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);

        this.QueuedMaps.Should().BeEmpty("the map draws no rock");
    }

    [Fact]
    public void ApplyPropChanged_TreeDestroyed_MarksItsChunkOnce()
    {
        (int x, int y, _) = this.FindTree();

        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);
        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);

        this.QueuedMaps.Should().Equal((Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
    }

    [Fact]
    public void ApplyPropChanged_Damaged_UpdatesWorldAndQueuesAnImpactWithoutANumber()
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        this.Hold(this.FindChopTool(prop.Destructibility.HarvestTier));
        float before = prop.Destructibility.CurrentDurability;

        this.ApplyProp(x, y, before - 10f, isDestroyed: false);

        _world.Props.TryGetPropAt(x, y, out MapProp after).Should().BeTrue();
        after.Destructibility.CurrentDurability.Should().Be(before - 10f);
        this.QueuedMaps.Should().BeEmpty();
        PropImpactEvent impact = this.Impacts.Should().ContainSingle().Subject;
        impact.TileX.Should().Be(x);
        impact.TileY.Should().Be(y);
        impact.DamageDealt.Should().BeApproximately(10f, 0.001f);
        impact.IsDestroyed.Should().BeFalse();
        impact.WasTierBlocked.Should().BeFalse();
        impact.Previous.Destructibility.CurrentDurability.Should().Be(before);
        this.Combat.Should().BeEmpty("the number is written when the blow is shown");
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPropChanged_Destroyed_CarriesThePropAsItStoodAndDestroysIt()
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        this.Hold(this.FindChopTool(prop.Destructibility.HarvestTier));

        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);

        _world.Props.TryGetPropAt(x, y, out MapProp after).Should().BeTrue();
        after.Destructibility.IsDestroyed.Should().BeTrue();
        PropImpactEvent impact = this.Impacts.Should().ContainSingle().Subject;
        impact.IsDestroyed.Should().BeTrue();
        impact.Previous.Destructibility.IsDestroyed.Should().BeFalse();
        impact.Previous.Type.Should().Be(prop.Type);
        this.Combat.Should().BeEmpty("the last blow is no critical hit");
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPropChanged_TreeFelledToAStump_BreaksLikeADestroyedPropAndLeavesTheStump()
    {
        (int x, int y, MapProp tree) = this.FindTree();
        this.Hold(this.FindChopTool(tree.Destructibility.HarvestTier));

        _applier.ApplyPropChanged(x, y, 30f, isDestroyed: false, TreeGrowthStage.Stump, heroCouldStrike: true);

        _world.Props.TryGetPropAt(x, y, out MapProp stump).Should().BeTrue();
        stump.GrowthStage.Should().Be(TreeGrowthStage.Stump, "ADR-040: a felled tree is a stump the client draws");
        stump.Destructibility.IsDestroyed.Should().BeFalse();
        stump.Destructibility.CurrentDurability.Should().Be(30f, "the stump has its own durability scale");
        stump.HasCanopy.Should().BeFalse();
        this.QueuedMaps.Should().Equal((Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
        this.Impacts.Should().ContainSingle().Which.IsDestroyed.Should().BeTrue("felling shows the break feedback");
    }

    [Fact]
    public void ApplyPropChanged_StumpGrowsIntoASapling_IsQuiet()
    {
        (int x, int y, MapProp tree) = this.FindTree();
        _applier.ApplyPropChanged(x, y, 30f, isDestroyed: false, TreeGrowthStage.Stump, heroCouldStrike: true);
        this.Impacts.Clear();
        this.Combat.Clear();

        _applier.ApplyPropChanged(x, y, 10f, isDestroyed: false, TreeGrowthStage.Sapling, heroCouldStrike: true);

        _world.Props.TryGetPropAt(x, y, out MapProp sapling).Should().BeTrue();
        sapling.GrowthStage.Should().Be(TreeGrowthStage.Sapling);
        sapling.Type.Should().Be(tree.Type);
        this.Impacts.Should().BeEmpty("growth is not a hit");
        this.Combat.Should().BeEmpty();
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPropChanged_DuplicateDestroyPacket_DoesNotWarnAboutTheToolTier()
    {
        // A second "destroyed" update deals no damage; it must not be mistaken for a tier-blocked strike.
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Mineral, minTier: 1);
        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);
        this.Impacts.Clear();
        this.Combat.Clear();

        this.ApplyProp(x, y, durability: 0f, isDestroyed: true);

        prop.Destructibility.HarvestTier.Should().BeGreaterThan(0);
        this.Impacts.Should().ContainSingle().Which.WasTierBlocked.Should().BeFalse();
        this.Combat.Should().BeEmpty();
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPropChanged_NoDamageOnTieredMineralBareHanded_WarnsWithTheRequiredTier()
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Mineral, minTier: 1);
        byte tier = prop.Destructibility.HarvestTier;
        string expected = ToolWarningText.Describe(ToolStrikeOutcome.InsufficientTier, tier);

        this.ApplyProp(x, y, prop.Destructibility.CurrentDurability, isDestroyed: false);

        expected.Should().NotBeNullOrWhiteSpace();
        PropImpactEvent impact = this.Impacts.Should().ContainSingle().Subject;
        impact.WasTierBlocked.Should().BeTrue();
        impact.DamageDealt.Should().Be(0f);
        CombatFeedbackEvent warning = this.Combat.Should().ContainSingle().Subject;
        warning.Label.Should().Be(expected);
        warning.Amount.Should().Be(0f);
        this.Hud.Select(n => n.Text).Should().Equal(expected);
    }

    [Fact]
    public void ApplyPropChanged_NoDamageWithASuitableTool_StillReportsTheTierWarning()
    {
        // The server refused the strike even though the client thinks the tool is fine: show the tier warning anyway.
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        byte tier = prop.Destructibility.HarvestTier;
        this.Hold(this.FindChopTool(tier));

        this.ApplyProp(x, y, prop.Destructibility.CurrentDurability, isDestroyed: false);

        this.Hud.Select(n => n.Text).Should().Equal(ToolWarningText.Describe(ToolStrikeOutcome.InsufficientTier, tier));
        this.Impacts.Should().ContainSingle().Which.WasTierBlocked.Should().BeTrue();
    }

    [Theory]
    [InlineData(5f)] // a chop that lands, with a sword selected
    [InlineData(0f)] // a chop the server refused as too weak
    public void ApplyPropChanged_AStrikeTheHeroCouldNotHaveMade_WarnsOfNothingAndStillUpdatesTheProp(float damage)
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        this.Hold(this.FindItem(static def => def.Category == ItemCategory.Weapon));
        float durability = prop.Destructibility.CurrentDurability - damage;

        this.ApplyProp(x, y, durability, isDestroyed: false, heroCouldStrike: false);

        this.Hud.Should().BeEmpty();
        this.Combat.Should().NotContain(e => e.Label != null);
        _world.Props.TryGetPropAt(x, y, out MapProp after).Should().BeTrue();
        after.Destructibility.CurrentDurability.Should().Be(durability);
    }

    [Fact]
    public void ApplyPropChanged_SwordChopsWood_QueuesTheMisuseWarning()
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        this.Hold(this.FindItem(static def => def.Category == ItemCategory.Weapon));

        this.ApplyProp(x, y, prop.Destructibility.CurrentDurability - 5f, isDestroyed: false);

        this.Impacts.Should().ContainSingle().Which.DamageDealt.Should().BeApproximately(5f, 0.001f);
        this.Hud.Select(n => n.Text).Should().Equal(ToolWarningText.Describe(ToolStrikeOutcome.SwordMisuseOnWood, prop.Destructibility.HarvestTier));
    }

    [Fact]
    public void ApplyPropChanged_SwordChipsStone_WarnsOfNoWood()
    {
        // Stone is evaluated as a mineral strike (blunted blade), whose warning is not surfaced on a damaging hit.
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Mineral, minTier: 0);
        this.Hold(this.FindItem(static def => def.Category == ItemCategory.Weapon));

        this.ApplyProp(x, y, prop.Destructibility.CurrentDurability - 5f, isDestroyed: false);

        this.Impacts.Should().ContainSingle().Which.DamageDealt.Should().BeApproximately(5f, 0.001f);
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPropChanged_ChipUnderHalfAPoint_QueuesTheImpactOnly()
    {
        (int x, int y, MapProp prop) = this.FindProp(PropCategory.Flora, minTier: 0);
        this.Hold(this.FindItem(static def => def.Category == ItemCategory.Weapon));

        this.ApplyProp(x, y, prop.Destructibility.CurrentDurability - 0.3f, isDestroyed: false);

        this.Impacts.Should().ContainSingle().Which.WasTierBlocked.Should().BeFalse();
        this.Combat.Should().BeEmpty();
        this.Hud.Should().BeEmpty();
    }

    [Fact]
    public void ApplyStructureChanged_PlacesThenDemolishes_AndMarksTheChunkDirtyEachTime()
    {
        (int x, int y) = this.FindEmptyTile();
        (int, int) chunk = (Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));

        _applier.ApplyStructureChanged(x, y, (byte)StructureKind.WoodWall, doorState: 0);

        _world.Buildings.TryGetStructure(x, y, out StructureTile wall).Should().BeTrue();
        wall.Type.Should().Be(StructureKind.WoodWall);

        _applier.ApplyStructureChanged(x, y, structureType: 0, doorState: 0);

        _world.Buildings.TryGetStructure(x, y, out _).Should().BeFalse();
        this.QueuedMaps.Should().Equal([chunk], "a chunk is listed once");
    }

    [Theory]
    [InlineData(DoorState.Open)]
    [InlineData(DoorState.Closed)]
    public void ApplyStructureChanged_Door_EndsInTheAuthoritativeDoorState(DoorState state)
    {
        (int x, int y) = this.FindEmptyTile();

        _applier.ApplyStructureChanged(x, y, (byte)StructureKind.WoodDoor, (byte)state);

        _world.Buildings.TryGetStructure(x, y, out StructureTile door).Should().BeTrue();
        door.Category.Should().Be(StructureCategory.Door);
        door.DoorState.Should().Be(state);
    }

    // Each chunk listed for a mesh is baked once when next drawn, and no other chunk is.
    [Fact]
    public void ApplyPropChanged_FelledTree_ChangesTheMapAndBakesNoTerrain()
    {
        (int x, int y, _) = this.FindTree();

        _applier.ApplyPropChanged(x, y, 30f, isDestroyed: false, TreeGrowthStage.Stump, heroCouldStrike: true);

        this.QueuedMaps.Should().Equal((Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
        this.QueuedMeshes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(StructureKind.WoodWall, 16, 1)] // middle of the chunk
    [InlineData(StructureKind.WoodWall, 31, 2)] // on its edge
    [InlineData(StructureKind.WoodWall, 26, 2)] // inside, but its roof tint crosses the edge
    [InlineData(StructureKind.WoodDoor, 26, 1)] // a door holds no roof up
    [InlineData(StructureKind.WoodFloor, 26, 1)]
    [InlineData(StructureKind.WoodFloor, 31, 2)]
    public void ApplyStructureChanged_BakesOnlyTheChunksItsPictureReaches(StructureKind kind, int tileX, int bakes)
    {
        _applier.ApplyStructureChanged(tileX, 16, (byte)kind, doorState: 0);

        this.QueuedMeshes.Should().HaveCount(bakes).And.Contain((0, 0));
        _applier.World.Changed.Clear();
        _applier.ApplyStructureChanged(tileX, 16, structureType: 0, doorState: 0);
        this.QueuedMeshes.Should().HaveCount(bakes);
    }

    [Fact]
    public void ApplyStructureChanged_WallBesideAnEdge_NamesOnlyItsOwnChunkAsChanged()
    {
        _applier.ApplyStructureChanged(31, 16, (byte)StructureKind.WoodWall, doorState: 0);

        this.QueuedMeshes.Should().BeEquivalentTo([(0, 0), (1, 0)]);
        this.QueuedTiles.Should().Equal((0, 0));
    }

    [Fact]
    public void ApplyChunkRefresh_AWallThePushDidNotName_NamesOnlyItsOwnChunkAsChanged()
    {
        ChunkDelta answer = this.ServerDelta(static server => server.Buildings.ForcePlaceStructure(31, 16, StructureKind.WoodWall));

        _applier.ApplyChunkRefresh(answer);

        this.QueuedMeshes.Should().Contain((1, 0));
        this.QueuedTiles.Should().Equal((0, 0));
    }

    [Fact]
    public void ApplyStructureChanged_OpeningALongRoom_BakesTheFarEndThatLosesItsRoof()
    {
        for (int x = 4; x <= 45; x++)
        {
            _world.Buildings.ForcePlaceStructure(x, 10, StructureKind.WoodWall);
            _world.Buildings.ForcePlaceStructure(x, 13, StructureKind.WoodWall);
        }

        for (int y = 11; y <= 12; y++)
        {
            _world.Buildings.ForcePlaceStructure(4, y, StructureKind.WoodWall);
            _world.Buildings.ForcePlaceStructure(45, y, StructureKind.WoodWall);
        }

        _world.Buildings.Roofs.IsRoofedAt(40, 11).Should().BeTrue();

        _applier.ApplyStructureChanged(4, 11, structureType: 0, doorState: 0);

        _world.Buildings.Roofs.IsRoofedAt(40, 11).Should().BeFalse();
        this.QueuedMeshes.Should().Contain((1, 0));
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(4, 11, (byte)StructureKind.WoodWall, doorState: 0);
        this.QueuedMeshes.Should().Contain((1, 0), "closing it tints the far end again");
    }

    [Fact]
    public void ApplyStructureChanged_ChestThatRepairsARun_BakesTheHalfAcrossTheBorder()
    {
        _world.Buildings.ForcePlaceStructure(31, 16, StructureKind.WoodChest);
        _world.Buildings.ForcePlaceStructure(32, 16, StructureKind.WoodChest);
        ChestPairing.Resolve(_world.Buildings, 32, 16).IsDouble.Should().BeTrue();

        _applier.ApplyStructureChanged(30, 16, (byte)StructureKind.WoodChest, doorState: 0);

        ChestPairing.Resolve(_world.Buildings, 32, 16).IsDouble.Should().BeFalse();
        this.QueuedMeshes.Should().Contain((1, 0));
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(30, 16, structureType: 0, doorState: 0);

        ChestPairing.Resolve(_world.Buildings, 32, 16).IsDouble.Should().BeTrue();
        this.QueuedMeshes.Should().Contain((1, 0));
    }

    [Fact]
    public void ApplyStructureChanged_BridgeThatTurnsAWideDeck_BakesTheFarTileAcrossTheBorder()
    {
        for (int y = 16; y <= 17; y++)
        {
            _world.Buildings.ForcePlaceStructure(31, y, StructureKind.WoodBridge);
            _world.Buildings.ForcePlaceStructure(32, y, StructureKind.WoodBridge);
        }

        GroundVertex[] before = this.BakeBridge(32, 16);

        _applier.ApplyStructureChanged(30, 16, (byte)StructureKind.WoodBridge, doorState: 0);

        this.BakeBridge(32, 16).Should().NotEqual(before, "the far tile turns with the longer run");
        this.QueuedMeshes.Should().Contain((1, 0));
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(30, 16, structureType: 0, doorState: 0);

        this.BakeBridge(32, 16).Should().Equal(before);
        this.QueuedMeshes.Should().Contain((1, 0));
    }

    [Theory]
    [InlineData(StructureKind.StoneWall)]
    [InlineData(StructureKind.WoodDoor)]
    [InlineData(StructureKind.WoodFloor)]
    public void ApplyStructureChanged_RepairFromOnePercentToFull_BakesNothing(StructureKind kind)
    {
        _applier.ApplyStructureChanged(31, 16, (byte)kind, doorState: 0);
        _world.Buildings.TryGetStructure(31, 16, out StructureTile built).Should().BeTrue();
        _ = _world.Buildings.ApplyDamage(31, 16, built.MaxDurability * 0.99f, out _);
        _applier.World.Changed.Clear();

        // Every step of a repair sends the structure again with its new health, which no mesh draws.
        for (int step = 2; step <= 100; step += 2)
        {
            _applier.ApplyStructureChanged(31, 16, (byte)kind, doorState: 0);
        }

        this.QueuedMeshes.Should().BeEmpty();
    }

    [Fact]
    public void ApplyStructureChanged_DoorOpensAndShuts_BakesItsChunkEachTime()
    {
        _applier.ApplyStructureChanged(16, 16, (byte)StructureKind.WoodDoor, doorState: 0);
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(16, 16, (byte)StructureKind.WoodDoor, (byte)DoorState.HoldOpen);
        this.QueuedMeshes.Should().Equal((0, 0));
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(16, 16, (byte)StructureKind.WoodDoor, doorState: 0);
        this.QueuedMeshes.Should().Equal((0, 0));
    }

    // The delta as the server holds it: the client's own, with what the pushes did not say written over it.
    private ChunkDelta ServerDelta(Action<ChunkWorld2D> change)
    {
        ChunkWorld2D server = new(new ProceduralWorldGenerator(1337UL));
        _ = server.Chunks.GetOrCreate(0, 0);
        if (_world.TryGetDelta(0, 0, out ChunkDelta? held) && held is not null)
        {
            _ = server.ImportDelta(ChunkDelta.Deserialize(held.Serialize(0UL), 0UL, StructureCatalog.LoadEmbedded()));
        }

        change(server);
        server.TryGetDelta(0, 0, out ChunkDelta? delta).Should().BeTrue();
        return ChunkDelta.Deserialize(delta!.Serialize(0UL), 0UL, StructureCatalog.LoadEmbedded());
    }

    private Dictionary<(int, int), GroundVertex[]> BakeAround()
    {
        ChunkGeometryBaker baker = new();
        Dictionary<(int, int), GroundVertex[]> meshes = [];
        for (int cy = -1; cy <= 1; cy++)
        {
            for (int cx = -1; cx <= 1; cx++)
            {
                ChunkMeshBuilder builder = new();
                baker.Bake(builder, _world.Chunks.GetOrCreate(cx, cy), _world, art: null);
                meshes[(cx, cy)] = builder.Vertices.ToArray();
            }
        }

        return meshes;
    }

    [Theory]
    [InlineData(16, 1)] // the answer only repeats the push, in the middle of the chunk
    [InlineData(31, 2)] // on the border
    public void ApplyChunkRefresh_AfterItsPush_BakesNothingMore(int tileX, int bakes)
    {
        _applier.ApplyStructureChanged(tileX, 16, (byte)StructureKind.WoodWall, doorState: 0);
        this.QueuedMeshes.Should().HaveCount(bakes);
        _applier.World.Changed.Clear();

        _applier.ApplyChunkRefresh(this.ServerDelta(static _ => { }));

        this.QueuedMeshes.Should().BeEmpty("the push already queued what the tile reaches");
    }

    [Theory]
    [InlineData(StructureKind.WoodWall, 31, 16, 2)]
    [InlineData(StructureKind.WoodFloor, 31, 16, 2)]
    [InlineData(StructureKind.WoodFloor, 31, 31, 4)]
    [InlineData(StructureKind.WoodDoor, 16, 16, 1)]
    public void ApplyChunkRefresh_ChangeNoPushToldOf_BakesExactlyWhatItReaches(StructureKind kind, int tileX, int tileY, int bakes)
    {
        Dictionary<(int, int), GroundVertex[]> before = this.BakeAround();

        _applier.ApplyChunkRefresh(this.ServerDelta(server => server.Buildings.ForcePlaceStructure(tileX, tileY, kind)));

        this.QueuedMeshes.Should().HaveCount(bakes);
        Dictionary<(int, int), GroundVertex[]> after = this.BakeAround();
        foreach (((int, int) chunk, GroundVertex[] mesh) in after)
        {
            if (!this.QueuedMeshes.Contains(chunk))
            {
                mesh.Should().Equal(before[chunk], "chunk {0} was not queued, so its old mesh must still be right", chunk);
            }
        }
    }

    [Fact]
    public void ApplyChunkRefresh_DemolishedWallThatOpensALongRoom_BakesTheFarEnd()
    {
        for (int x = 4; x <= 45; x++)
        {
            _world.Buildings.ForcePlaceStructure(x, 10, StructureKind.WoodWall);
            _world.Buildings.ForcePlaceStructure(x, 13, StructureKind.WoodWall);
        }

        for (int y = 11; y <= 12; y++)
        {
            _world.Buildings.ForcePlaceStructure(4, y, StructureKind.WoodWall);
            _world.Buildings.ForcePlaceStructure(45, y, StructureKind.WoodWall);
        }

        Dictionary<(int, int), GroundVertex[]> before = this.BakeAround();

        _applier.ApplyChunkRefresh(this.ServerDelta(static server => server.Buildings.TryDemolishStructure(4, 11).Should().BeTrue()));

        _world.Buildings.Roofs.IsRoofedAt(40, 11).Should().BeFalse();
        this.QueuedMeshes.Should().Contain((0, 0)).And.Contain((1, 0));
        foreach (((int, int) chunk, GroundVertex[] mesh) in this.BakeAround())
        {
            if (!this.QueuedMeshes.Contains(chunk))
            {
                mesh.Should().Equal(before[chunk], "chunk {0} was not queued", chunk);
            }
        }
    }

    [Fact]
    public void ApplyChunkRefresh_SiteTheClientOnlyLearnsOfHere_BakesAcrossItsBorder()
    {
        _world.SiteBook.ImportSite(StructureKind.WoodWall, StructureRotation.North, Footprint.Tile(31, 16), ConstructionStage.Blueprint, 0f);
        ChunkDelta answer = this.ServerDelta(static server => server.Buildings.ForcePlaceStructure(16, 16, StructureKind.WoodFloor));
        answer.Buildings.RemoveSite(31, 16); // cancelled on the server

        _applier.ApplyChunkRefresh(answer);

        this.QueuedMeshes.Should().Contain((1, 0), "a door across the border turns towards a wall site");
    }

    [Fact]
    public void ApplyChunkRefresh_FurnitureFinishedOnABridge_ReachesAlongTheRun()
    {
        ChunkDelta answer = this.ServerDelta(static server => server.Buildings.ForcePlaceStructure(16, 16, StructureKind.Furnace));
        answer.Buildings.SetStructureRecord(16, 16, new StructureRecord(0UL, 0, 0, StructureRotation.North, StructureKind.WoodBridge));

        _applier.ApplyChunkRefresh(answer);

        this.QueuedMeshes.Should().HaveCount(9);
    }

    [Fact]
    public void ApplyStructureChanged_ThreeRefusedBlows_SayItOnceInThreeSeconds()
    {
        _world.Buildings.ForcePlaceStructure(4, 4, StructureKind.WoodWall);

        this.Refuse(4, 4, at: 10.0);
        this.Refuse(4, 4, at: 11.0);
        this.Refuse(4, 4, at: 12.9);
        this.Hud.Should().ContainSingle().Which.Should().Be(HudNotice.Warning(GameText.Get("build.result.permission_denied")));

        this.Refuse(4, 4, at: 13.1);
        this.Hud.Should().HaveCount(2);
    }

    [Fact]
    public void ApplyStructureChanged_NoBlowOfTheHeros_SaysNothing()
    {
        _world.Buildings.ForcePlaceStructure(4, 4, StructureKind.WoodWall);

        _applier.ApplyStructureChanged(4, 4, (byte)StructureKind.WoodWall, 0);
        _applier.ApplyStructureChanged(4, 4, (byte)StructureKind.WoodWall, 0, isDamaged: true, answersBlowAt: 10.0);
        _applier.ApplyStructureChanged(4, 4, structureType: 0, doorState: 0, answersBlowAt: 20.0);

        this.Hud.Should().BeEmpty();
    }

    private void Refuse(int x, int y, double at) =>
        _applier.ApplyStructureChanged(x, y, (byte)StructureKind.WoodWall, 0, answersBlowAt: at);

    private GroundVertex[] BakeBridge(int x, int y)
    {
        ChunkMeshBuilder builder = new();
        FloorBaker.Bake(builder, x, y, x * 32f, y * 32f, StructureKind.WoodBridge, _world, 32f);
        return builder.Vertices.ToArray();
    }

    private void ApplyProp(int x, int y, float durability, bool isDestroyed, bool heroCouldStrike = true) =>
        _applier.ApplyPropChanged(x, y, durability, isDestroyed, TreeGrowthStage.Mature, heroCouldStrike);

    private void Hold(ItemArchetype item) =>
        this.Held.SetSlot(HotbarSlot, new ItemSlot(item.Id, 1, InstanceId: 1, Durability: MathF.Max(1f, item.MaxDurability)));

    private ItemArchetype FindChopTool(byte tier) => this.FindItem(def =>
        def.Category == ItemCategory.Tool && def.Capabilities.HasFlag(ToolCapabilities.ChopFlora) && def.HarvestTier >= tier);

    private ItemArchetype FindItem(Func<ItemArchetype, bool> match)
    {
        foreach (ItemArchetype def in _items.Rules.Items.All)
        {
            if (match(def))
            {
                return def;
            }
        }

        throw new InvalidOperationException("the item catalog has no matching item");
    }

    private (int X, int Y, MapProp Prop) FindProp(PropCategory category, byte minTier)
    {
        for (int y = -48; y < 48; y++)
        {
            for (int x = -48; x < 48; x++)
            {
                if (_world.Props.TryGetPropAt(x, y, out MapProp prop) &&
                    prop.Category == category &&
                    prop.Destructibility is { IsDestructible: true, IsDestroyed: false, CurrentDurability: > 20f } d &&
                    d.HarvestTier >= minTier)
                {
                    return (x, y, prop);
                }
            }
        }

        throw new InvalidOperationException($"seed 1337 has no destructible {category} prop of tier >= {minTier} near spawn");
    }

    private (int X, int Y, MapProp Prop) FindTree()
    {
        for (int y = -48; y < 48; y++)
        {
            for (int x = -48; x < 48; x++)
            {
                if (_world.Props.TryGetPropAt(x, y, out MapProp prop) && MapProp.IsTree(prop.Type))
                {
                    return (x, y, prop);
                }
            }
        }

        throw new InvalidOperationException("seed 1337 has no tree near spawn");
    }

    [Theory]
    [InlineData(StructureKind.WoodDoor, DoorState.HoldOpen)]
    [InlineData(StructureKind.WoodDoor, DoorState.Open)]
    [InlineData(StructureKind.Furnace, DoorState.Open)]
    public void ApplyStructureChanged_TakesTheStateTheServerSent(StructureKind kind, DoorState state)
    {
        (int x, int y) = this.FindEmptyTile();

        _applier.ApplyStructureChanged(x, y, (byte)kind, (byte)state);

        _world.Buildings.TryGetStructure(x, y, out StructureTile placed).Should().BeTrue();
        placed.DoorState.Should().Be(state);
    }

    [Theory]
    [InlineData(StructureKind.Furnace)]
    [InlineData(StructureKind.WoodDoor)]
    public void ApplyStructureChanged_OnlyTheStateOfAPieceOnABridge_BakesItsOwnChunk(StructureKind kind)
    {
        _applier.ApplyStructureChanged(30, 16, (byte)kind, doorState: 0);
        _world.Records.SetRecord(30, 16, new StructureRecord(1UL, 0, 0, StructureRotation.North, StructureKind.WoodBridge));
        _applier.World.Changed.Clear();

        _applier.ApplyStructureChanged(30, 16, (byte)kind, (byte)DoorState.Open);

        _world.Records.TryGetRecord(30, 16, out StructureRecord record).Should().BeTrue();
        record.FloorBeneath.Should().Be(StructureKind.WoodBridge, "the piece still stands on the bridge");
        this.QueuedMeshes.Should().ContainSingle();
    }

    [Fact]
    public void ApplyStructureChanged_NoRoofMarkOnBareGround_IsSetAndTakenBack()
    {
        (int x, int y) = this.FindEmptyTile();

        _applier.ApplyStructureChanged(x, y, structureType: 0, doorState: 0, noRoof: true);

        _world.Buildings.Roofs.IsNoRoofAt(x, y).Should().BeTrue();
        this.QueuedMeshes.Should().NotBeEmpty("the roof picture changes at once");

        _applier.ApplyStructureChanged(x, y, structureType: 0, doorState: 0, noRoof: false);

        _world.Buildings.Roofs.IsNoRoofAt(x, y).Should().BeFalse();
    }

    private (int X, int Y) FindEmptyTile()
    {
        for (int y = -48; y < 48; y++)
        {
            for (int x = -48; x < 48; x++)
            {
                if (!_world.Props.TryGetPropAt(x, y, out _) && !_world.Buildings.TryGetStructure(x, y, out _))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("no empty tile near spawn");
    }
}
