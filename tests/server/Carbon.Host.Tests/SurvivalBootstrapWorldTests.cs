// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Presence;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Maps.Props.Growth;

namespace Carbon.Host.Tests;

/// <summary>
/// A newly created character enters the world with nothing and must reach its first tools with server commands alone: gather
/// loose stones, branches and fiber by hand at spawn, punch trees for more wood, and craft the wood tools by hand.
/// </summary>
public sealed class SurvivalBootstrapWorldTests
{
    private const ulong Seed = 1337UL;
    private const float TileSize = 32f;
    private const ulong Connection = 811UL;

    /// <summary>
    /// Short delays, with a felled oak's stump grown back to a full tree after 30 s instead of 45 min, so the
    /// axe can be compared with bare hands on the same tree.
    /// </summary>
    private static readonly PropRegrowthRules s_regrowth = PropRegrowthRules.LoadFromJson(
        """
        {
          "unseenWithinTiles": 64,
          "blockedRetrySeconds": 1,
          "regrowSeconds": { "dryBush": 5 },
          "trees": {
            "deferWithinTiles": 0,
            "stump": { "seconds": 10, "durability": 30, "yield": 1, "saplingChance": 0.5 },
            "sapling": { "seconds": 10, "durability": 10, "yield": 0 },
            "young": { "seconds": 10, "durabilityShare": 0.5, "yield": 1 },
            "mature": { "yield": 3, "saplingChance": 0.2 },
            "dig": { "bareHandDamage": 4, "axeEfficiency": 0.5 }
          }
        }
        """);

    [Fact]
    public async Task EmptyHandedCharacter_PunchesTreesAndBushesByHandCraftsWoodAxe_AndThenChopsATreeFaster()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-bootstrap-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            (AuthoritativeWorld world, RecordingOutboundSink sink, (int X, int Y) spawnTile) =
                await EnterFreshCharacterAsync(factory).ConfigureAwait(true);
            ChunkWorld2D mirror = new(new ProceduralWorldGenerator(Seed), TileSize, 0.0008f);

            // 1. Gather wood by punching an oak tree and plant fiber by tearing dry bushes outside the empty spawn clearing.
            List<(int X, int Y)> oaks = FindProps(mirror, spawnTile, 40, MapPropKind.OakTree);
            List<(int X, int Y)> bushes = FindProps(mirror, spawnTile, 45, MapPropKind.DryBush);

            WalkTo(world, sink, TileCenter(oaks[0]));
            int punches = StrikeUntilGone(world, oaks[0], untilStump: true);
            PickUpNewLoot(world, sink);

            foreach ((int X, int Y) tile in bushes.Take(2))
            {
                WalkTo(world, sink, TileCenter(tile));
                SelectEmptyHotbarSlot(world);
                StrikeUntilGone(world, tile).Should().BePositive($"the dry bush at {tile} is torn up by hand");
                PickUpNewLoot(world, sink);
            }

            Count(world, StarterGameCatalog.WoodLog).Should().BeGreaterThanOrEqualTo(3, "a punched-down oak drops logs");

            // 2. Craft rope and the wood axe without a station.
            world.ItemRules.RecipeCatalog.TryGetByCode("rope", out CraftingRecipe? rope).Should().BeTrue();
            world.ItemRules.RecipeCatalog.TryGetByCode("wood_axe", out CraftingRecipe? axe).Should().BeTrue();
            world.TryCraftRecipe(Connection, (ushort)rope!.Id, 1).Should().Be(OpStatus.Ok, "rope is a hand recipe");
            world.TryCraftRecipe(Connection, (ushort)axe!.Id, 1).Should().Be(OpStatus.Ok, "the wood axe is a hand recipe");
            (ushort axeSlot, ItemSlot _) = Inventory(world).Single(s => s.Slot.ItemId == StarterGameCatalog.WoodAxe);

            // 3. Chop a second oak with the crafted wood axe and compare against bare-hand punches.
            WalkTo(world, sink, TileCenter(oaks[1]));
            world.TrySelectHotbarSlot(Connection, (byte)axeSlot).Should().Be(OpStatus.Ok);
            int chops = StrikeUntilGone(world, oaks[1], untilStump: true);

            punches.Should().BeGreaterThan(1, "bare hands fell a tree slowly");
            chops.Should().BePositive("the wood axe fells an oak cleanly");
            chops.Should().BeLessThan(punches, "the wood axe chops faster than bare hands");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task EmptyHandedCharacter_CraftsEveryWoodToolByHand_AndTheWoodPickaxeMinesABoulderHandsCannot()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-wood-tier-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            (AuthoritativeWorld world, RecordingOutboundSink sink, (int X, int Y) spawnTile) =
                await EnterFreshCharacterAsync(factory).ConfigureAwait(true);
            ChunkWorld2D mirror = new(new ProceduralWorldGenerator(Seed), TileSize, 0.0008f);
            ItemCatalog items = world.ItemRules.ItemCatalog;

            // 1. Gather wood by punching oak trees and fiber from dry bushes with bare hands.
            foreach ((int X, int Y) tree in FindProps(mirror, spawnTile, 60, MapPropKind.OakTree).Take(3))
            {
                WalkTo(world, sink, TileCenter(tree));
                SelectEmptyHotbarSlot(world);
                StrikeUntilGone(world, tree, untilStump: true).Should().BeGreaterThan(1, "bare hands fell an oak slowly");
                PickUpNewLoot(world, sink);
            }

            List<(int X, int Y)> bushes = FindProps(mirror, spawnTile, 45, MapPropKind.DryBush);
            uint fiber = items.ResolveId("plant_fiber");
            for (int round = 0; round < 5 && Count(world, fiber) < 8; round++)
            {
                if (round > 0)
                {
                    StepTicks(world, 30 * 6);
                }

                foreach ((int X, int Y) bush in bushes.Take(4))
                {
                    WalkTo(world, sink, TileCenter(bush));
                    SelectEmptyHotbarSlot(world);
                    _ = StrikeUntilGone(world, bush);
                    PickUpNewLoot(world, sink);
                }
            }

            Count(world, StarterGameCatalog.WoodLog).Should().BeGreaterThanOrEqualTo(8, "punched oaks provide logs for all wood tools");
            Count(world, fiber).Should().BeGreaterThanOrEqualTo(8);

            // 2. Every wood tool is a hand recipe: no station required.
            Craft(world, "rope", 2);
            Craft(world, "wood_plank", 3);
            Craft(world, "wood_axe", 1);
            Craft(world, "wood_pickaxe", 1);
            Craft(world, "wood_sword", 1);
            uint pickaxe = items.ResolveId("wood_pickaxe");
            Count(world, StarterGameCatalog.WoodAxe).Should().Be(1);
            Count(world, pickaxe).Should().Be(1);
            Count(world, items.ResolveId("wood_sword")).Should().Be(1);

            // 3. A boulder resists bare hands but breaks to the wood pickaxe, dropping stone.
            (int X, int Y) boulder = FindProps(mirror, spawnTile, 60, MapPropKind.Boulder).First();
            WalkTo(world, sink, TileCenter(boulder), TileSize * 1.5f, mirror);
            SelectEmptyHotbarSlot(world);
            StepTicks(world, 30);
            world.TryHarvestProp(Connection, boulder.X, boulder.Y).Status.Should().Be(OpStatus.Forbidden, "bare hands cannot mine a boulder");

            ushort pickSlot = Inventory(world).Single(s => s.Slot.ItemId == pickaxe).SlotIndex;
            world.TrySelectHotbarSlot(Connection, (byte)pickSlot).Should().Be(OpStatus.Ok);
            int stoneBefore = Count(world, TestItemIds.StoneChunk);
            StrikeUntilGone(world, boulder).Should().BePositive("the wood pickaxe mines a boulder");
            PickUpNewLoot(world, sink);
            Count(world, TestItemIds.StoneChunk).Should().BeGreaterThan(stoneBefore, "a mined boulder drops stone for the stone tier");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    /// <summary>Creates a fresh character the way the CreateCharacter handler does (at the world spawn) and enters it.</summary>
    private static async Task<(AuthoritativeWorld World, RecordingOutboundSink Sink, (int X, int Y) SpawnTile)> EnterFreshCharacterAsync(SqliteConnectionFactory factory)
    {
        await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
        SqlAccountStore accounts = new(new SqliteDatabase(factory));
        SqlCharacterStore characters = new(new SqliteDatabase(factory));
        RecordingOutboundSink sink = new();
        Carbon.Creatures.CreatureContent loaded = Carbon.Creatures.CreatureContent.LoadDefault();
        Carbon.Creatures.CreatureContent noWildMonsters = loaded with { Spawning = loaded.Spawning with { SafeZoneRadius = 1_000_000f } };
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            WorldSeed = Seed,
            TileSize = TileSize,
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
            CharacterStore = characters,
            WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
            Creatures = noWildMonsters,
            Entropy = TestGameplayEntropy.Create(Seed),
            PropRegrowth = s_regrowth,
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(true);

        Vector2 spawn = world.DefaultSpawnWorldPosition;
        using TestAccounts auth = new(accounts, characters, new Pbkdf2PasswordHasher());
        AuthOutcome account = await auth.Registration.RegisterAsync("bootstrap", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        CharacterCreateOutcome created = await auth.Characters.CreateCharacterAsync(account.AccountId, "bootstrap", TestLooks.Human, spawn.X, spawn.Y).ConfigureAwait(true);
        created.Succeeded.Should().BeTrue();
        CharacterRecord hero = (await characters.FindByIdAsync(created.Character!.Id).ConfigureAwait(true))!;
        world.TryEnterWorld(Connection, hero).Status.Should().Be(OpStatus.Ok);
        Inventory(world).Should().BeEmpty("a new character starts with nothing (ADR-030)");
        return (world, sink, ((int)MathF.Floor(spawn.X / TileSize), (int)MathF.Floor(spawn.Y / TileSize)));
    }

    private static void SelectEmptyHotbarSlot(AuthoritativeWorld world)
    {
        HashSet<ushort> occupied = [.. Inventory(world).Select(s => s.SlotIndex)];
        byte emptyHand = (byte)Enumerable.Range(0, 8).First(i => !occupied.Contains((ushort)i));
        world.TrySelectHotbarSlot(Connection, emptyHand).Should().Be(OpStatus.Ok);
    }

    private static void Craft(AuthoritativeWorld world, string recipeCode, ushort quantity)
    {
        world.ItemRules.RecipeCatalog.TryGetByCode(recipeCode, out CraftingRecipe? recipe).Should().BeTrue();
        world.TryCraftRecipe(Connection, (ushort)recipe!.Id, quantity).Should().Be(OpStatus.Ok, $"'{recipeCode}' is a hand recipe and its materials were gathered");
    }

    private static Vector2 TileCenter((int X, int Y) tile) => new((tile.X + 0.5f) * TileSize, (tile.Y + 0.5f) * TileSize);

    private static List<(int X, int Y)> FindProps(ChunkWorld2D world, (int X, int Y) center, int radius, MapPropKind type)
    {
        List<(int X, int Y)> found = [];
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (world.Props.TryGetPropAt(center.X + dx, center.Y + dy, out MapProp prop) && prop.Type == type)
                {
                    found.Add((center.X + dx, center.Y + dy));
                }
            }
        }

        found.Should().NotBeEmpty($"the seeded world has a {type} within {radius} tiles of spawn");
        return [.. found.OrderBy(t => ((t.X - center.X) * (t.X - center.X)) + ((t.Y - center.Y) * (t.Y - center.Y)))];
    }

    /// <summary>Steers the character toward <paramref name="target"/>, using <paramref name="navWorld"/> A* waypoints when provided.</summary>
    private static void WalkTo(AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 target, float stopDistance = TileSize, ChunkWorld2D? navWorld = null)
    {
        if (navWorld is not null)
        {
            Vector2 startPos = sink.SelfPositions[Connection];
            (int X, int Y) startTile = ((int)MathF.Floor(startPos.X / TileSize), (int)MathF.Floor(startPos.Y / TileSize));
            (int X, int Y) goalTile = ((int)MathF.Floor(target.X / TileSize), (int)MathF.Floor(target.Y / TileSize));
            (int X, int Y)? approachTile = FindWalkableNeighbor(navWorld, goalTile);
            if (approachTile.HasValue)
            {
                Span<(int X, int Y)> path = stackalloc (int X, int Y)[512];
                GridPathfinder pathfinder = new(2048);
                ITileWalkabilityGrid jumpGrid = navWorld.NavGrid.ForTerrainMask(uint.MaxValue & ~Carbon.Physics.Obstacles.TerrainMask.Grounded);
                if (pathfinder.FindPath(jumpGrid, startTile, approachTile.Value, path, out int pathLen) == PathSearchStatus.Found)
                {
                    for (int i = 1; i < pathLen; i++)
                    {
                        bool crossesCliff = navWorld.NavGrid.GetHeightLevel(path[i - 1].X, path[i - 1].Y) != navWorld.NavGrid.GetHeightLevel(path[i].X, path[i].Y);
                        WalkToDirect(world, sink, TileCenter(path[i]), i == pathLen - 1 ? TileSize * 0.5f : TileSize * 0.75f, jumpOnStart: crossesCliff);
                    }

                    if (Vector2.Distance(sink.SelfPositions[Connection], target) <= stopDistance)
                    {
                        return;
                    }
                }
            }
        }

        WalkToDirect(world, sink, target, stopDistance);
    }

    private static (int X, int Y)? FindWalkableNeighbor(ChunkWorld2D navWorld, (int X, int Y) tile)
    {
        ReadOnlySpan<(int Dx, int Dy)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];
        foreach ((int dx, int dy) in dirs)
        {
            (int nx, int ny) = (tile.X + dx, tile.Y + dy);
            if (navWorld.NavGrid.IsWalkable(nx, ny) &&
                (!navWorld.Props.TryGetPropAt(nx, ny, out MapProp prop) || !prop.HasCollision))
            {
                return (nx, ny);
            }
        }

        return null;
    }

    private static void WalkToDirect(AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 target, float stopDistance, bool jumpOnStart = false)
    {
        uint clientTick = 1U;
        Vector2 lastCheckPos = default;
        int detourTicksRemaining = 0;
        int consecutiveDetours = 0;
        float detourSign = 1f;
        for (int tick = 0; tick < 30 * 90; tick++)
        {
            world.StepFixedTick();
            Vector2 at = sink.SelfPositions[Connection];
            if (tick == 0)
            {
                lastCheckPos = at;
            }

            Vector2 toTarget = target - at;
            if (toTarget.Length() <= stopDistance)
            {
                world.EnqueueMoveInput(Connection, clientTick++, Vector2.Zero, sprint: false);
                world.StepFixedTick();
                return;
            }

            Vector2 dir = Vector2.Normalize(toTarget);
            if (detourTicksRemaining > 0)
            {
                detourTicksRemaining--;
                bool jumpDuringDetour = detourTicksRemaining == 23;
                Vector2 perp = new(-dir.Y * detourSign, dir.X * detourSign);
                world.EnqueueMoveInput(Connection, clientTick++, Vector2.Normalize((dir * 0.25f) + (perp * 0.95f)), sprint: false, jump: jumpDuringDetour);
                continue;
            }

            bool stuckJump = false;
            if (tick > 0 && tick % 8 == 0)
            {
                if (Vector2.Distance(at, lastCheckPos) < 2f)
                {
                    consecutiveDetours++;
                    detourTicksRemaining = 24;
                    stuckJump = true;
                    if (consecutiveDetours >= 15)
                    {
                        detourSign = -detourSign;
                        consecutiveDetours = 0;
                    }
                }
                else
                {
                    consecutiveDetours = 0;
                }

                lastCheckPos = at;
            }

            world.EnqueueMoveInput(Connection, clientTick++, dir, sprint: false, jump: (jumpOnStart && tick == 0) || stuckJump);
        }

        throw new InvalidOperationException($"could not walk to {target}");
    }

    /// <summary>
    /// Strikes the prop by hand or with the selected tool until it breaks (a tree: until it is felled to a stump, when
    /// <paramref name="untilStump"/>); returns the strikes that landed.
    /// </summary>
    private static int StrikeUntilGone(AuthoritativeWorld world, (int X, int Y) tile, bool untilStump = false)
    {
        int landed = 0;
        for (int attempt = 0; attempt < 2000; attempt++)
        {
            if (untilStump && RegrowthWorldFixture.Probe(world, Connection, tile.X, tile.Y).Stage == TreeGrowthStage.Stump)
            {
                return landed;
            }

            OpStatus status = world.TryHarvestProp(Connection, tile.X, tile.Y).Status;
            if (status == OpStatus.NotFound)
            {
                return landed;
            }

            status.Should().BeOneOf([OpStatus.Ok, OpStatus.RateLimited], $"the prop at {tile} must not resist the strike");
            if (status == OpStatus.Ok)
            {
                landed++;
            }

            world.StepFixedTick();
        }

        throw new InvalidOperationException($"the prop at {tile} never broke");
    }

    private static void PickUpNewLoot(AuthoritativeWorld world, RecordingOutboundSink sink)
    {
        world.StepFixedTick();
        ulong[] loot = [.. sink.Spawns
            .Where(s => s.ConnectionId == Connection && s.Snapshot.Kind == EntityKind.LootDrop)
            .Select(s => s.Snapshot.NetworkId)
            .Distinct()];
        foreach (ulong id in loot)
        {
            _ = world.EnqueuePickupLoot(Connection, id);
            world.StepFixedTick();
        }

        sink.Spawns.RemoveAll(s => s.Snapshot.Kind == EntityKind.LootDrop);
    }

    private static List<(ushort SlotIndex, ItemSlot Slot)> Inventory(AuthoritativeWorld world)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        world.TryGetInventorySnapshot(Connection, slots).Should().BeTrue();
        return [.. slots.Where(s => !s.Slot.IsEmpty)];
    }

    private static int Count(AuthoritativeWorld world, uint itemId) =>
        Inventory(world).Where(s => s.Slot.ItemId == itemId).Sum(s => s.Slot.Quantity);

    private static void StepTicks(AuthoritativeWorld world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.StepFixedTick();
        }
    }
}
