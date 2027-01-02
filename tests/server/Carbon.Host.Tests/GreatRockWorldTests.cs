// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Economy.Treasure;
using Carbon.Items.Containers;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A great rock opened in the authoritative world: what lies there and what comes out (ADR-228 D2, D3).</summary>
public sealed class GreatRockWorldTests
{
    private const ulong Seed = 1337UL;
    private const ulong Digger = 3581UL;

    [Fact]
    public void WithTheSameSeedAndAnotherSecret_TheContentsDiffer()
    {
        Fixture one = new(secret: 1UL);
        Fixture again = new(secret: 1UL);
        Fixture other = new(secret: 2UL);

        List<(uint Item, int Quantity)[]> first = one.Contents(60);
        again.Contents(60).Should().BeEquivalentTo(first, o => o.WithStrictOrdering(), "the draw is the secret's alone");
        other.Contents(60).Should().NotBeEquivalentTo(first, o => o.WithStrictOrdering());
    }

    [Fact]
    public void WithTheSameSeedAndAnotherSecret_TheRocksStandTheSame()
    {
        Fixture one = new(secret: 1UL);
        Fixture other = new(secret: 2UL);
        one.Enter();
        other.Enter();

        MapProp[] rocks = one.Rocks();

        rocks.Should().NotBeEmpty();
        other.Rocks().Should().Equal(rocks, "nothing of a standing rock knows what it will hold");
    }

    [Fact]
    public void EveryItemOfThePlacesBand_LiesThereSooner_OrLater_AndNothingElse()
    {
        Fixture f = new(secret: 1UL);

        uint[] seen = [.. f.Contents(300).SelectMany(content => content).Select(content => content.Item).Distinct().Order()];

        seen.Should().Equal(f.Band.Contents.Where(c => c.ItemId != 0U).Select(c => c.ItemId).Distinct().Order());
    }

    [Fact]
    public void AMonster_ComesOutAfterAPause()
    {
        Fixture f = new(secret: 1UL);
        f.Enter();
        int rock = f.FirstRockWithAMonster();

        f.Open(rock);
        f.Step(1);
        f.Monsters().Should().Be(0, "the rock splits first");
        f.Step(TestWorld.TickRate);

        f.Monsters().Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMonster_CalledWhereNobodyIsLeft_NeitherComesNorLeavesTheFallback(bool chunkUnloaded)
    {
        Fixture f = new(secret: 1UL);
        f.Enter();
        f.Open(f.FirstRockWithAMonster());
        int before = f.Lying(f.Band.Fallback.ItemId);

        if (chunkUnloaded)
        {
            f.UnloadUnderTheDigger();
        }
        else
        {
            f.WalkTheDiggerOff();
        }

        f.Step(TestWorld.TickRate);

        f.Monsters().Should().Be(0);
        f.Lying(f.Band.Fallback.ItemId).Should().Be(before);
    }

    [Fact]
    public void WhereNoMonsterCanCome_TheRockGivesTheBandsMostCommonOre()
    {
        // The world holds one monster at most, so all but the first rock find no room.
        Fixture f = new(secret: 1UL, worldRoom: 1);
        f.Enter();
        for (int rock = 0; rock < 200; rock++)
        {
            f.Open(rock);
        }

        int before = f.Lying(f.Band.Fallback.ItemId);
        f.Step(TestWorld.TickRate);

        f.Monsters().Should().Be(1);
        f.Lying(f.Band.Fallback.ItemId).Should().BeGreaterThan(before);
    }

    private sealed class Fixture
    {
        private readonly int _x;
        private readonly int _y;

        public Fixture(ulong secret, int worldRoom = 0)
        {
            this.World = TestWorld.Create(new RecordingSink(), d => d with
            {
                WorldId = "caverns",
                WorldKind = WorldKind.Dungeon,
                GeneratorKind = WorldGeneratorKinds.Cavern,
                WorldSeed = Seed,
                Creatures = Still(worldRoom),
                Economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", ShippedTreasure()))),
                Entropy = TestGameplayEntropy.Create(secret),
            });
            (_x, _y) = FirstLode();
            int tier = this.World.Chunks.Generator.Caves!.SiteOfTile(_x, _y).ZoneTier;
            this.World.Features.Tables.Treasure!.GreatRocks.TryGetBand(tier, out GreatRockBand band).Should().BeTrue();
            this.Band = band;
        }

        public AuthoritativeWorld World { get; }

        public GreatRockBand Band { get; }

        public void Enter()
        {
            Vector2 at = new((_x + 2.5f) * 32f, (_y + 0.5f) * 32f);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Digger", 100UL, default, at.X, at.Y, 100_000f, 100_000f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Digger, hero).Status.Should().Be(OpStatus.Ok);
            this.World.Chunks.UpdateAroundPosition(at, chunkRadius: 2, evictionRadius: 16);
            this.Step(1);
        }

        public MapProp[] Rocks()
        {
            List<MapProp> rocks = [];
            foreach (Chunk2D chunk in this.World.Chunks.Chunks.Active)
            {
                rocks.AddRange(chunk.Props.Where(prop => prop.Type == MapPropKind.GreatRock));
            }

            return [.. rocks.OrderBy(prop => prop.WorldPositionX).ThenBy(prop => prop.WorldPositionY)];
        }

        public void WalkTheDiggerOff()
        {
            this.World.Players.TryGetByConnection(Digger, out PlayerState? digger).Should().BeTrue();
            this.World.Simulation.Entities.GetTransform(digger!.Entity).Position += new Vector2(100f * 32f, 0f);
        }

        // Every stream that keeps the chunks goes far off, while the digger still stands there.
        public void UnloadUnderTheDigger()
        {
            Vector2 far = new(100_000f, 100_000f);
            this.World.Chunks.UpdateAroundPosition(far, chunkRadius: 1, evictionRadius: 2, stream: Digger);
            this.World.Chunks.UpdateAroundPosition(far, chunkRadius: 1, evictionRadius: 2);
            this.World.Chunks.Chunks.TryGet(Chunk2D.ToChunkCoord(_x), Chunk2D.ToChunkCoord(_y), out _).Should().BeFalse();
        }

        // Rocks of one place, told apart by their tiles, so each has a draw of its own.
        public void Open(int rock)
        {
            this.World.Players.TryGetByConnection(Digger, out PlayerState? digger);
            this.World.Features.GreatRocks.Opened(digger, _x + (rock % 20 * 3), _y + (rock / 20 * 3));
        }

        // What each of so many rocks left on the ground at once; a rock with nothing more, or a monster, is an empty entry.
        public List<(uint Item, int Quantity)[]> Contents(int rocks)
        {
            List<(uint, int)[]> contents = [];
            for (int rock = 0; rock < rocks; rock++)
            {
                Dictionary<uint, int> before = this.Lying();
                this.Open(rock);
                contents.Add([.. this.Lying().Where(l => l.Value != before.GetValueOrDefault(l.Key)).Select(l => (l.Key, l.Value - before.GetValueOrDefault(l.Key)))]);
            }

            return contents;
        }

        public int FirstRockWithAMonster()
        {
            // The same draw as the world's, made ahead without opening anything.
            for (int rock = 0; rock < 400; rock++)
            {
                ulong tick = this.World.Features.Clock.CurrentTick;
                int x = _x + (rock % 20 * 3);
                int y = _y + (rock / 20 * 3);
                Carbon.Primitives.Random.DeterministicRandom random = TestGameplayEntropy.Create(1UL).KeyAt(tick)
                    .CreateRandom(Carbon.Primitives.Random.GameplayDomain.GreatRock, tick, (ulong)TileKey.Pack(x, y));
                if (this.Band.Roll(ref random).IsMonster)
                {
                    return rock;
                }
            }

            throw new InvalidOperationException("No rock holds a monster.");
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public int Lying(uint item) => this.Lying().GetValueOrDefault(item);

        private Dictionary<uint, int> Lying() =>
            this.World.LyingLoot.Entries.GroupBy(e => e.Item.ItemId).ToDictionary(g => g.Key, g => g.Sum(e => e.Item.Quantity));

        public int Monsters() => this.World.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots.Length;

        private static string ShippedTreasure() =>
            File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "treasure.json"));

        // No wanderers above ground or below, so that every monster seen came out of a rock.
        private static CreatureContent Still(int worldRoom)
        {
            CreatureContent loaded = TestCreatures.WithoutWanderers();
            SpawningConfig spawning = loaded.Spawning;
            DungeonSpawningConfig dungeon = (spawning.Dungeon ?? new DungeonSpawningConfig()) with { PlayerBudget = 0 };
            return loaded with { Spawning = spawning with { Dungeon = dungeon, WorldBudget = worldRoom } };
        }

        private static (int X, int Y) FirstLode()
        {
            CavernWorldGenerator generator = new(Seed);
            for (int cy = -8; cy <= 8; cy++)
            {
                for (int cx = -8; cx <= 8; cx++)
                {
                    if (generator.MotherlodeOf(cx, cy) is { Ore: MapPropKind.GoldVein } site)
                    {
                        return (site.TileX, site.TileY);
                    }
                }
            }

            throw new InvalidOperationException("The seed holds no gold motherlode.");
        }
    }
}
