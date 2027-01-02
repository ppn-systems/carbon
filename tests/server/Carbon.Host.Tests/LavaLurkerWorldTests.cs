// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>The one that lies under the lava (ADR-227 D10): born in a lake, woken by a wader or a blow, home again after.</summary>
public sealed class LavaLurkerWorldTests(ITestOutputHelper output)
{
    private const ulong Seed = 1337UL;
    private const ulong Conn = 1UL;
    private const int TickRate = TestWorld.TickRate;
    private const float Tile = 32f;
    private const int Wide = 12;

    private static readonly ChunkWorld2D s_ground = new(new UnderworldWorldGenerator(Seed), tileSize: Tile);
    private static readonly (int X, int Y) s_shore = FindLake(s_ground);

    [Fact]
    public void Spawner_PutsItOnlyFarFromEveryShore_OneToAStretch()
    {
        int total = 0;
        foreach (ulong seed in new ulong[] { Seed, 7UL, 99UL, 5UL, 11UL })
        {
            ChunkWorld2D ground = new(new UnderworldWorldGenerator(seed), tileSize: Tile);
            (int x, int y) = FindLake(ground);
            AuthoritativeWorld world = CreateWorld(seed);
            _ = Enter(world, TileSpace.Middle(x - 2, y, Tile));
            HashSet<Entity> seen = [];
            List<Vector2> born = [];
            for (int tick = 0; tick < TickRate * 20; tick++)
            {
                world.StepFixedTick();
                foreach (Entity lurker in Lurkers(world))
                {
                    if (seen.Add(lurker))
                    {
                        born.Add(world.Simulation.Entities.GetTransform(lurker).Position);
                    }
                }
            }

            OnlyDeepInLava(ground, born, seed);
            for (int i = 0; i < born.Count; i++)
            {
                for (int j = i + 1; j < born.Count; j++)
                {
                    Vector2.Distance(born[i], born[j]).Should().BeGreaterThanOrEqualTo(768f, "seed {0}", seed);
                }
            }

            total += born.Count;
        }

        total.Should().BeGreaterThanOrEqualTo(3, "the lakes around a walker hold some");
    }

    [Fact]
    public void Surface_OfAPoolInAnotherLand_HoldsNoLurker()
    {
        ChunkWorld2D ground = new(new UnderworldWorldGenerator(Seed), tileSize: Tile);
        ChunkWorldSpawnSurface surface = new(ground, 0, 0);

        surface.TrySampleSpawnLava(LavaTile(ground, fire: true), 0).Should().BeTrue();
        surface.TrySampleSpawnLava(LavaTile(ground, fire: false), 0).Should().BeFalse("the lakes of the monsters are the Sea of Fire's");
    }

    private static Vector2 LavaTile(ChunkWorld2D world, bool fire)
    {
        for (int y = -600; y < 600; y++)
        {
            for (int x = -600; x < 600; x++)
            {
                MapTile tile = world.Ground.PeekTile(x, y);
                if (tile.IsLava && tile.Biome == BiomeKind.SeaOfFire == fire && !world.Props.HasSolidPropAt(x, y))
                {
                    return TileSpace.Middle(x, y, Tile);
                }
            }
        }

        throw new InvalidOperationException("No such lava near the origin.");
    }

    private static void OnlyDeepInLava(ChunkWorld2D ground, List<Vector2> born, ulong seed)
    {
        foreach (Vector2 at in born)
        {
            (int tx, int ty) = TileSpace.TileOf(at, Tile);
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    MapTile tile = ground.Ground.PeekTile(tx + dx, ty + dy);
                    tile.IsLava.Should().BeTrue("seed {0}: born at {1}", seed, at);
                }
            }
        }
    }

    [Fact]
    public void OneOnTheShore_DoesNotWakeIt_OneWhoWadesDoes()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(3);

        Step(world, tortoise, TickRate * 5);

        Brain(world, tortoise).IsLyingHidden().Should().BeTrue("four tiles off, but on dry ground");

        Put(world, hero, TileSpace.Middle(s_shore.X, s_shore.Y, Tile));
        Step(world, tortoise, TickRate / 2);

        Brain(world, tortoise).IsLyingHidden().Should().BeFalse();
    }

    [Fact]
    public void ABlow_WakesIt_FromTheShoreToo()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(3);
        Step(world, tortoise, 2);

        Span<Entity> scratch = new Entity[32];
        BlowResponse.Struck(world.Simulation, tortoise, hero.Entity, 5f, uint.MaxValue, scratch);
        Step(world, tortoise, TickRate / 2);

        Brain(world, tortoise).IsLyingHidden().Should().BeFalse();
    }

    [Fact]
    public void DrawnAshore_ItGoesAFewTilesOnly_ThenBackUnderTheLava()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(3);
        Put(world, hero, TileSpace.Middle(s_shore.X, s_shore.Y, Tile));
        Step(world, tortoise, TickRate * 2);
        Put(world, hero, TileSpace.Middle(s_shore.X - 3, s_shore.Y, Tile));
        float farthest = 0f;
        void Watch() => farthest = MathF.Max(farthest, (s_shore.X * Tile) - Position(world, tortoise).X);

        for (int i = 0; i < TickRate * 8; i++)
        {
            Step(world, tortoise, 1);
            Watch();
        }

        Put(world, hero, TileSpace.Middle(s_shore.X - 30, s_shore.Y, Tile));
        for (int i = 0; i < TickRate * 20; i++)
        {
            Step(world, tortoise, 1);
            Watch();
        }

        farthest.Should().BeInRange(0f, 4.5f * Tile, "it follows out of the lava, but not far");
        LavaShore.IsInLava(s_ground, Position(world, tortoise)).Should().BeTrue();
        Brain(world, tortoise).IsLyingHidden().Should().BeTrue();
        HealthComponent health = world.Simulation.Entities.GetHealth(tortoise);
        health.Current.Should().Be(health.Max);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeroOfItsLevel_WhoWadesAndTurnsBack_GetsOutAlive(bool waitsUntilItHasComeUp)
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(6);
        HealthComponent whole = world.Simulation.Entities.GetHealth(hero.Entity);
        uint input = 0U;
        void Walk(float east)
        {
            world.EnqueueMoveInput(Conn, ++input, new Vector2(east, 0f), sprint: false);
            Step(world, tortoise, 1);
        }

        bool Shows() => waitsUntilItHasComeUp
            ? Brain(world, tortoise).State != AiState.Hidden
            : !Brain(world, tortoise).IsLyingHidden();
        for (int i = 0; i < TickRate * 4 && !Shows(); i++)
        {
            Walk(1f);
        }

        Shows().Should().BeTrue();
        float least = whole.Current;
        for (int i = 0; i < TickRate * 15; i++)
        {
            Walk(-1f);
            least = MathF.Min(least, world.Simulation.Entities.GetHealth(hero.Entity).Current);
        }

        output.WriteLine($"level {world.Simulation.Entities.GetComponent<MonsterComponent>(tortoise).Level}: least health {least:F0} of {whole.Max:F0}");
        least.Should().BeGreaterThan(0f);
        LavaShore.IsInLava(s_ground, world.Simulation.Entities.GetTransform(hero.Entity).Position).Should().BeFalse();
    }

    [Fact]
    public void AHeroOfItsLevel_WhoIsBesideItWhenItShows_AndTurnsBackAtOnce_GetsOutAlive()
    {
        // Seven tiles out in a lake and two from it.
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(8);
        Put(world, hero, TileSpace.Middle(s_shore.X + 6, s_shore.Y, Tile));
        for (int i = 0; i < TickRate && Brain(world, tortoise).IsLyingHidden(); i++)
        {
            Step(world, tortoise, 1);
        }

        Brain(world, tortoise).IsLyingHidden().Should().BeFalse();
        float least = world.Simulation.Entities.GetHealth(hero.Entity).Current;
        for (uint input = 1U; input <= TickRate * 15; input++)
        {
            world.EnqueueMoveInput(Conn, input, new Vector2(-1f, 0f), sprint: false);
            Step(world, tortoise, 1);
            least = MathF.Min(least, world.Simulation.Entities.GetHealth(hero.Entity).Current);
        }

        output.WriteLine($"least health {least:F0}");
        least.Should().BeGreaterThan(0f);
        LavaShore.IsInLava(s_ground, Position(world, hero.Entity)).Should().BeFalse();
    }

    [Fact]
    public void AHeroOfItsLevel_WhoStands_IsStruck_AndLivesThroughTheFirstBlow()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(8);
        Put(world, hero, TileSpace.Middle(s_shore.X + 6, s_shore.Y, Tile));
        HealthComponent whole = world.Simulation.Entities.GetHealth(hero.Entity);
        float left = whole.Current;
        float blow = 0f;

        // Lava and its burning take a few in a hundred at a time, so a fifth at once is the blow.
        for (int i = 0; i < TickRate * 5 && blow < whole.Max * 0.2f; i++)
        {
            float was = left;
            Step(world, tortoise, 1);
            left = world.Simulation.Entities.GetHealth(hero.Entity).Current;
            blow = was - left;
        }

        output.WriteLine($"blow {blow:F0}, left {left:F0} of {whole.Max:F0}");
        blow.Should().BeGreaterThanOrEqualTo(whole.Max * 0.2f, "it comes up and strikes");
        left.Should().BeGreaterThan(0f, "its first blow does not kill");
    }

    [Fact]
    public void TheHiddenBit_TellsAClientWhatTheServerHolds()
    {
        RecordingSink sink = new();
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(3, sink);
        Step(world, tortoise, TickRate);
        ulong networkId = WorldProbe.Actors(world).Keys.Single(id => world.Simulation.TryGetEntityByNetworkId(id, out Entity entity) && entity == tortoise);
        ushort spawned = sink.Spawns.Last(x => x.Snapshot.NetworkId == networkId).Snapshot.VisualEffects;
        bool Told() => ((ActorVisualEffectMask)(sink.LastVisualEffects.TryGetValue(networkId, out ushort delta) ? delta : spawned))
            .HasFlag(ActorVisualEffectMask.Hidden);
        Told().Should().BeTrue("the shore sees that it lies hidden");

        Put(world, hero, TileSpace.Middle(s_shore.X, s_shore.Y, Tile));
        for (int tick = 0; tick < TickRate; tick++)
        {
            Step(world, tortoise, 1);
            Told().Should().Be(Brain(world, tortoise).IsLyingHidden(), "tick {0}", tick);
        }

        Told().Should().BeFalse();
    }

    [Fact]
    public void KilledInTheLava_ItsLootLiesWhereItsKillerCanStand()
    {
        (AuthoritativeWorld world, PlayerState hero, Entity tortoise) = Lake(6, economy: GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory));
        Step(world, tortoise, 1);
        ulong networkId = WorldProbe.Actors(world).Keys.Single(id => world.Simulation.TryGetEntityByNetworkId(id, out Entity entity) && entity == tortoise);

        lock (WorldProbe.Gate(world))
        {
            WorldProbe.Deaths(world).OnHurt(hero, networkId, 1000f, isKilled: true);
            WorldProbe.Deaths(world).Die(tortoise);
        }

        world.StepFixedTick();

        ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<LootDropComponent>().EntitySlots;
        slots.Length.Should().BeGreaterThan(0, "its gold at the least");
        foreach (int slot in slots)
        {
            Vector2 lies = Position(world, world.Simulation.Entities.GetEntity(slot));
            (int x, int y) = TileSpace.TileOf(lies, Tile);
            LavaShore.IsInLava(s_ground, lies).Should().BeFalse();
            s_ground.NavGrid.IsWalkable(x, y).Should().BeTrue();
        }
    }

    // A world whose only monster is a tortoise lying so many tiles into a lake, and on the shore a hero of its level in iron
    // (worn from level 8), with no attribute spent.
    private static (AuthoritativeWorld World, PlayerState Hero, Entity Tortoise) Lake(int into, TestSinks? sink = null, GameEconomy? economy = null)
    {
        AuthoritativeWorld world = CreateWorld(Seed, sink, economy);
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        SpawningConfig spawning = SpawningCompiler.LoadFromJson(
            File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "spawning.json"))).ForUnderworld();
        catalog.TryGetIndex("magma_tortoise", out ushort index).Should().BeTrue();
        MonsterDefinition def = catalog.GetDefinition(index);
        Vector2 lies = TileSpace.Middle(s_shore.X + into, s_shore.Y, Tile);
        ScaledMonsterStats stats = new MonsterScaling(spawning).Compute(lies.Length(), isNight: false, def);
        ulong power = ProgressionConfig.LoadShippedDefaults().StagePower.GetStagePowerThreshold(stats.Level);
        PlayerState hero = Enter(world, TileSpace.Middle(s_shore.X - 1, s_shore.Y, Tile), power, "iron_helmet", "iron_chestplate", "iron_leggings", "iron_boots");
        Entity tortoise = MonsterFactory.Spawn(
            world.Simulation, catalog, new MonsterBirth(index, lies, stats, spawning.MonsterLayer, spawning.TargetLayerMask));
        return (world, hero, tortoise);
    }

    // Steps with nothing else alive, so that only the tortoise speaks.
    private static void Step(AuthoritativeWorld world, Entity tortoise, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots;
            for (int s = slots.Length - 1; s >= 0; s--)
            {
                Entity other = world.Simulation.Entities.GetEntity(world.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots[s]);
                if (other != tortoise)
                {
                    world.Simulation.DespawnEntity(other);
                }
            }

            world.StepFixedTick();
        }
    }

    private static List<Entity> Lurkers(AuthoritativeWorld world)
    {
        List<Entity> lurkers = [];
        ReadOnlySpan<int> slots = world.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots;
        for (int s = 0; s < slots.Length; s++)
        {
            Entity monster = world.Simulation.Entities.GetEntity(slots[s]);
            if (world.Simulation.Entities.TryGetComponent(monster, out AiTacticsComponent tactics) && tactics.LurksInLava)
            {
                lurkers.Add(monster);
            }
        }

        return lurkers;
    }

    private static AiBrainComponent Brain(AuthoritativeWorld world, Entity monster) =>
        world.Simulation.Entities.GetComponent<AiBrainComponent>(monster);

    private static Vector2 Position(AuthoritativeWorld world, Entity entity) =>
        world.Simulation.Entities.GetTransform(entity).Position;

    private static void Put(AuthoritativeWorld world, PlayerState hero, Vector2 at) =>
        world.Simulation.Entities.SetTransform(hero.Entity, new Transform2D(at));

    private static PlayerState Enter(AuthoritativeWorld world, Vector2 at, ulong power = 0UL, params string[] armour)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < armour.Length; i++)
        {
            inventory.SetSlot(PlayerInventoryLayout.HeadSlot + i, new ItemSlot(rules.ItemCatalog.ResolveId(armour[i]), 1, 0, 100f));
        }

        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Delver", power, default, at.X, at.Y, 10_000f, 10_000f, 0, InventoryBinaryCodec.Serialize(inventory), DateTimeOffset.UnixEpoch);
        _ = world.TryEnterWorld(Conn, record);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.ProtectedUntilTick = 0UL;
        return hero;
    }

    private static AuthoritativeWorld CreateWorld(ulong seed, TestSinks? sink = null, GameEconomy? economy = null) => TestWorld.Create(sink ?? new TestSinks(), d => d with
    {
        Economy = economy,
        WorldId = "underworld",
        WorldKind = WorldKind.Dungeon,
        GeneratorKind = "underworld",
        WorldSeed = seed,
        TileSize = Tile,
        Frequency = ProceduralWorldGenerator.DefaultFrequency,
        Entropy = TestGameplayEntropy.Create(seed),
    });

    // Dry floor with a wide lake east of it: lava three tiles to either side of a line twelve tiles long.
    private static (int X, int Y) FindLake(ChunkWorld2D world)
    {
        for (int y = -600; y < 600; y += 3)
        {
            for (int x = -600; x < 600; x++)
            {
                MapTile floor = world.Ground.PeekTile(x - 1, y);
                if (!floor.IsDryGround || floor.HeightLevel != 0 || !world.NavGrid.IsWalkable(x - 1, y) || !world.NavGrid.IsWalkable(x - 3, y))
                {
                    continue;
                }

                bool fits = true;
                for (int dx = 0; dx < Wide && fits; dx++)
                {
                    for (int dy = dx < 3 ? 0 : -3; dy <= (dx < 3 ? 0 : 3) && fits; dy++)
                    {
                        MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                        fits = tile.IsLava && tile.Biome == BiomeKind.SeaOfFire;
                    }
                }

                if (fits)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No lake near the origin.");
    }
}
