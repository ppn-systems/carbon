// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Streaming;
using Carbon.Maps.Streaming.PropEditing;
using Carbon.Testing;
using Xunit;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-040: harvested flora comes back after its <c>props.json</c> delay, stone and ore never do, a picked branch stays
/// gone, a pending regrowth survives a restart, and the respawn scan does not allocate.
/// </summary>
public sealed class PropRegrowthTests
{
    private static readonly PropRegrowthRules s_regrowth = PropRegrowthRules.LoadEmbedded();

    private const ulong Seed = 42UL;

    /// <summary>A valid <c>trees</c> block for documents built in tests.</summary>
    internal const string TreesJson = """
        "trees": {
          "deferWithinTiles": 0,
          "stump": { "seconds": 30, "durability": 30, "yield": 1, "saplingChance": 0.5 },
          "sapling": { "seconds": 20, "durability": 10, "yield": 0 },
          "young": { "seconds": 10, "durabilityShare": 0.5, "yield": 2 },
          "mature": { "yield": 3, "saplingChance": 0.2 },
          "dig": { "bareHandDamage": 4, "axeEfficiency": 0.5 }
        }
        """;

    [Fact]
    public void LoadEmbedded_EveryStoneAndOreType_NeverComesBack()
    {
        PropRegrowthRules rules = PropRegrowthRules.LoadEmbedded();
        foreach (MapPropKind type in Enum.GetValues<MapPropKind>())
        {
            if (MapProp.CategoryOf(type) != PropCategory.Mineral)
            {
                continue;
            }

            Assert.Equal(0UL, rules.DelayTicks(type, tickRate: 30));
        }
    }

    [Fact]
    public void LoadFromJson_ListsAnOre_IsRejected()
    {
        const string Json = """{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": { "ironVein": 60 } }""";

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PropRegrowthRules.LoadFromJson(Json));

        Assert.Contains("ironVein", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": { "notAProp": 60 } }""")]
    [InlineData("""{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": { "1": 60 } }""")]
    [InlineData("""{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": { "bush": 0 } }""")]
    [InlineData("""{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": {} }""")]
    [InlineData("""{ "unseenWithinTiles": 64, "regrowSeconds": {} }""")]
    public void LoadFromJson_BadDocument_IsRejected(string json) =>
        Assert.Throws<InvalidDataException>(() => PropRegrowthRules.LoadFromJson(json));

    [Theory]
    [InlineData("")]
    [InlineData("\"unseenWithinTiles\": 0, ")]
    [InlineData("\"unseenWithinTiles\": -5, ")]
    [InlineData("\"unseenWithinTiles\": 100000, ")]
    public void LoadFromJson_UnseenDistanceMissingOrAbsurd_IsRefusedByName(string entry)
    {
        string json = "{ " + entry + "\"blockedRetrySeconds\": 10, \"regrowSeconds\": {}, " + TreesJson + "}";

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PropRegrowthRules.LoadFromJson(json));

        Assert.Contains("unseenWithinTiles", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WatchedWithinTiles_TreeBetweenStagesAndWholePlant_HaveTheirOwnDistance()
    {
        PropRegrowthRules rules = PropRegrowthRules.LoadFromJson(
            """{ "unseenWithinTiles": 40, "blockedRetrySeconds": 10, "regrowSeconds": {}, """ +
            TreesJson.Replace("\"deferWithinTiles\": 0", "\"deferWithinTiles\": 6", StringComparison.Ordinal) + "}");

        Assert.Equal(40, rules.WatchedWithinTiles(TreeGrowthStage.Mature));
        Assert.Equal(6, rules.WatchedWithinTiles(TreeGrowthStage.Stump));
        Assert.Equal(6, rules.WatchedWithinTiles(TreeGrowthStage.Sapling));
        Assert.Equal(6, rules.WatchedWithinTiles(TreeGrowthStage.Young));
    }

    [Fact]
    public void ProcessPropRespawns_BranchPickedUpUnderTheShippedRules_NeverComesBack()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProps(world, p => p.Type == MapPropKind.FallenBranch, count: 1, reach: 12)[0];
        ulong delay = s_regrowth.DelayTicks(MapPropKind.FallenBranch, tickRate: 30);
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: delay, out _));

        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(ulong.MaxValue, s_regrowth, 30, null, null, null));

        Assert.Equal(0UL, delay);
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp after));
        Assert.True(after.Destructibility.IsDestroyed, "a picked branch is gone, like a loose stone");
    }

    [Fact]
    public void DelaySeconds_MatchesConfiguredRegrowthAndNeverRegrowsMinerals()
    {
        PropRegrowthRules rules = PropRegrowthRules.LoadFromJson(
            """{ "unseenWithinTiles": 64, "blockedRetrySeconds": 10, "regrowSeconds": { "dryBush": 600, "deadTree": 2700 }, """ + TreesJson + "}");

        Assert.Equal(600f, rules.DelaySeconds(MapPropKind.DryBush));
        Assert.Equal(0f, rules.DelaySeconds(MapPropKind.LooseStones));
        Assert.Equal(2700f, rules.DelaySeconds(MapPropKind.DeadTree));
        Assert.Equal(18000UL, rules.DelayTicks(MapPropKind.DryBush, tickRate: 30));
    }

    [Fact]
    public void SpawnClearing_HasNoProps()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int sx, int sy) = world.SpawnTile;
        int found = 0;
        for (int dy = -SpawnClearingStage.Radius; dy <= SpawnClearingStage.Radius; dy++)
        {
            for (int dx = -SpawnClearingStage.Radius; dx <= SpawnClearingStage.Radius; dx++)
            {
                if (SpawnClearingStage.IsInClearing((sx, sy), sx + dx, sy + dy) && world.Props.TryGetPropAt(sx + dx, sy + dy, out _))
                {
                    found++;
                }
            }
        }

        Assert.Equal(0, found);
        Assert.False(SpawnClearingStage.IsInClearing((sx, sy), sx + SpawnClearingStage.Radius + 1, sy));
    }

    [Fact]
    public void ProcessPropRespawns_StoneDestroyedWithoutATimer_NeverComesBack()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => p.Category == PropCategory.Mineral);

        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out MapProp destroyed));
        Assert.True(destroyed.Destructibility.IsDestroyed);

        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(ulong.MaxValue, s_regrowth, 30, null, null, null));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp after));
        Assert.True(after.Destructibility.IsDestroyed, "stone and ore are permanent");
    }

    [Fact]
    public void ProcessPropRespawns_TreeDue_StandsAgainAtFullDurabilityInPlace()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => MapProp.IsTree(p.Type));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp standing));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 600UL, out _));
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> respawned = [];

        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(599UL, s_regrowth, 30, null, null, respawned));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(600UL, s_regrowth, 30, null, null, respawned));

        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp regrown));
        Assert.Equal(standing.Destructibility, regrown.Destructibility);
        Assert.Equal((x, y), (respawned[0].TileX, respawned[0].TileY));
        Assert.Equal(standing.Destructibility.MaxDurability, respawned[0].Durability);
    }

    [Fact]
    public void SerializeDeserialize_PendingRegrowthAcrossARestart_ComesBackAfterTheTimeThatWasLeft()
    {
        // Before the restart: felled at tick 1000, due at 1900; saved at tick 1300 (600 ticks left).
        ChunkWorld2D before = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(before, p => MapProp.IsTree(p.Type));
        Assert.True(before.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 1900UL, out _));
        Assert.True(before.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? saved));
        byte[] row = saved!.Serialize(currentTick: 1300UL);

        // After the restart the world tick starts again at 0.
        ChunkWorld2D after = new(new ProceduralWorldGenerator(Seed));
        after.ImportDelta(ChunkDelta.Deserialize(row, currentTick: 0UL, TestStructures.Shipped));
        Assert.True(after.Props.TryGetPropAt(x, y, out MapProp felled));
        Assert.True(felled.Destructibility.IsDestroyed, "the felled tree is still down after the restart");

        Assert.Equal(0, after.PropEdits.Regrowth.ProcessPropRespawns(599UL, s_regrowth, 30, null, null, null));
        Assert.Equal(1, after.PropEdits.Regrowth.ProcessPropRespawns(600UL, s_regrowth, 30, null, null, null));
        Assert.True(after.Props.TryGetPropAt(x, y, out MapProp regrown));
        Assert.False(regrown.Destructibility.IsDestroyed, "the regrowth timer survived the restart");
    }

    [Fact]
    public void Serialize_RespawnAlreadyDue_StaysPendingOnReload()
    {
        ChunkDelta delta = new(0, 0);
        delta.Props.SetPropState(3, 4, PropDestructibility.Create(50f) with { CurrentDurability = 0f, IsDestroyed = true }, respawnAtTick: 100UL, growth: default);

        ChunkDelta reloaded = ChunkDelta.Deserialize(delta.Serialize(currentTick: 500UL), currentTick: 0UL, TestStructures.Shipped);

        Assert.True(reloaded.Props.TryGetRespawnTick(3, 4, out ulong due));
        Assert.Equal(1UL, due);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    [InlineData((byte)7)]
    [InlineData((byte)9)]
    public void Deserialize_RowInARetiredFormat_IsRefused(byte format)
    {
        ChunkWorld2D source = new(new ProceduralWorldGenerator(Seed));
        ((int tx, int ty), _) = FindTreeAndStoneInOneChunk(source);
        Assert.True(source.PropEdits.Strikes.TryDamagePropAt(tx, ty, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out _));
        Assert.True(source.TryGetDelta(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty), out ChunkDelta? delta));
        byte[] oldRow = delta!.Serialize(currentTick: 0UL);
        oldRow[0] = format;

        FormatException refused = Assert.Throws<FormatException>(() => ChunkDelta.Deserialize(oldRow, currentTick: 0UL, TestStructures.Shipped));
        Assert.Contains($"format {format} is not supported", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ProcessPropRespawns_TileBlocked_WaitsAndGrowsOnceItIsFree()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => MapProp.IsTree(p.Type));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 100UL, out _));
        bool playerOnTile = true;
        bool IsBlocked(int tileX, int tileY) => playerOnTile && tileX == x && tileY == y;

        PropRegrowthRules rules = PropRegrowthRules.LoadFromJson(
            """{ "unseenWithinTiles": 64, "blockedRetrySeconds": 5, "regrowSeconds": {}, """ + TreesJson + "}");

        // 5 s at 10 ticks per second: a blocked prop tries again 50 ticks later.
        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(100UL, rules, 10, IsBlocked, null, respawnedProps: null));
        playerOnTile = false;
        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(149UL, rules, 10, IsBlocked, null, respawnedProps: null));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(150UL, rules, 10, IsBlocked, null, respawnedProps: null));
    }

    [Fact]
    public void ProcessPropRespawns_StructureOnTheStumpTile_NeverGrowsIntoIt()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => MapProp.IsTree(p.Type));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 100UL, out _));
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodFloor);

        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(10_000UL, s_regrowth, 30, null, null, null));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp stump));
        Assert.True(stump.Destructibility.IsDestroyed);
    }

    [Fact]
    public void ProcessPropRespawns_PendingAndDueRespawns_AllocatesNothing()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        List<(int X, int Y)> trees = FindProps(world, p => MapProp.IsTree(p.Type), count: 8);
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> respawned = new(16);
        static bool NeverBlocked(int tileX, int tileY) => false;
        Func<int, int, bool> blocked = NeverBlocked;
        static bool NeverWatched(int tileX, int tileY, int radius) => false;
        Func<int, int, int, bool> watched = NeverWatched;

        // Warm-up: one cycle grows the scratch lists to capacity.
        Fell(world, trees, respawnAt: 10UL);
        Assert.Equal(trees.Count, world.PropEdits.Regrowth.ProcessPropRespawns(10UL, s_regrowth, 30, blocked, watched, respawned));

        Fell(world, trees, respawnAt: 20UL);
        respawned.Clear();
        AllocationWindow open = AllocationProbe.Start();
        int pending = world.PropEdits.Regrowth.ProcessPropRespawns(19UL, s_regrowth, 30, blocked, watched, respawned);
        int due = world.PropEdits.Regrowth.ProcessPropRespawns(20UL, s_regrowth, 30, blocked, watched, respawned);
        AllocationResult window = open.Stop(2);

        Assert.Equal(0, pending);
        Assert.Equal(trees.Count, due);
        Assert.True(window.Bytes == 0, window.ToString());
    }

    [Fact]
    public void Pass_GrowsAsFarAsTheTicksAllow_AndBringsTheRestCloser()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        List<(int X, int Y)> trees = FindProps(world, p => MapProp.IsTree(p.Type), count: 2);
        ((int x, int y), (int lateX, int lateY)) = (trees[0], trees[1]);
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 1_000UL, out _));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(lateX, lateY, float.MaxValue, byte.MaxValue, respawnAtTick: 9_000UL, out _));
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> changed = [];
        List<(int ChunkX, int ChunkY)> waited = [];

        // From tick 500, 3000 ticks: the first is due, the second is not.
        world.PropEdits.Regrowth.Pass(3_000UL, currentTick: 500UL, new RegrowthConditions(s_regrowth, 30, null, null), changed, waited);

        Assert.Contains(changed, c => (c.TileX, c.TileY) == (x, y));
        Assert.DoesNotContain(changed, c => (c.TileX, c.TileY) == (lateX, lateY));
        Assert.NotEmpty(waited);
        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(5_999UL, s_regrowth, 30, (tx, ty) => (tx, ty) == (x, y), null, null));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(6_000UL, s_regrowth, 30, (tx, ty) => (tx, ty) == (x, y), null, null));
    }

    [Fact]
    public void Pass_WithAWholeNight_TakesATreeThroughEveryStageItHasTimeFor()
    {
        PropRegrowthRules rules = PropRegrowthRules.LoadFromJson(
            """{ "unseenWithinTiles": 64, "blockedRetrySeconds": 5, "regrowSeconds": {}, """ + TreesJson + "}");
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => MapProp.IsTree(p.Type));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 100UL, out _));
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> changed = [];

        // A stage of the test rules is 30, 20 and 10 s: at 10 ticks a second the tree stands after 100 + 200 + 100 ticks.
        world.PropEdits.Regrowth.Pass(2_750UL, currentTick: 0UL, new RegrowthConditions(rules, 10, null, null), changed, []);

        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp grown));
        Assert.False(grown.Destructibility.IsDestroyed);
        Assert.Equal(TreeGrowthStage.Mature, grown.GrowthStage);
        Assert.Equal(TreeGrowthStage.Mature, changed[^1].Stage);
    }

    [Fact]
    public void Pass_WatchedOrBuiltOver_WaitsAsEver()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindProp(world, p => MapProp.IsTree(p.Type));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 100UL, out _));
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> changed = [];

        world.PropEdits.Regrowth.Pass(5_000UL, currentTick: 0UL, new RegrowthConditions(s_regrowth, 30, null, static (_, _, _) => true), changed, []);

        Assert.Empty(changed);
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp stump));
        Assert.True(stump.Destructibility.IsDestroyed);
        // Seen, it tries again the blocked delay after the morning: 5000 ticks passed, so that far after now.
        ulong retry = s_regrowth.BlockedRetryTicks(30);
        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(retry - 1, s_regrowth, 30, null, null, null));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(retry, s_regrowth, 30, null, null, null));
    }

    private static void Fell(ChunkWorld2D world, List<(int X, int Y)> tiles, ulong respawnAt)
    {
        foreach ((int x, int y) in tiles)
        {
            Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAt, out _));
        }
    }

    private static ((int X, int Y) Tree, (int X, int Y) Stone) FindTreeAndStoneInOneChunk(ChunkWorld2D world)
    {
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                (int X, int Y)? tree = null;
                (int X, int Y)? stone = null;
                foreach (MapProp prop in world.Chunks.GetOrCreate(cx, cy).Props)
                {
                    (int X, int Y) tile = ((cx * Chunk2D.Size) + prop.LocalTileX, (cy * Chunk2D.Size) + prop.LocalTileY);
                    if (MapProp.IsTree(prop.Type))
                    {
                        tree ??= tile;
                    }
                    else if (prop.Category == PropCategory.Mineral && prop.Destructibility.IsDestructible && prop.Type != MapPropKind.LooseStones)
                    {
                        stone ??= tile;
                    }
                }

                if (tree is { } t && stone is { } s)
                {
                    return (t, s);
                }
            }
        }

        throw new InvalidOperationException("no chunk near the origin holds both a tree and stone");
    }

    private static (int X, int Y) FindProp(ChunkWorld2D world, Func<MapProp, bool> match) => FindProps(world, match, count: 1)[0];

    private static List<(int X, int Y)> FindProps(ChunkWorld2D world, Func<MapProp, bool> match, int count, int reach = 3)
    {
        List<(int X, int Y)> found = [];
        for (int cy = -reach; cy <= reach; cy++)
        {
            for (int cx = -reach; cx <= reach; cx++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (prop.Destructibility.IsDestructible && !prop.Destructibility.IsDestroyed && match(prop))
                    {
                        found.Add(((cx * Chunk2D.Size) + prop.LocalTileX, (cy * Chunk2D.Size) + prop.LocalTileY));
                        if (found.Count == count)
                        {
                            return found;
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("the seeded world has no such prop near the origin");
    }
}
