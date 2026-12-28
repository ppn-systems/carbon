// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Worlds;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A motherlode broken in the authoritative world: shares, the pack and its regrowth (ADR-194 D8 to D10).</summary>
public sealed class MotherlodeWorldTests
{
    private const ulong Seed = 1337UL;
    private const ulong First = 3581UL;
    private const ulong Second = 3582UL;

    [Fact]
    public void AStage_PaysEveryoneWhoStruck_AShareOfTheirOwn()
    {
        Fixture f = new();
        f.Enter(First, tilesAway: 2);
        f.Enter(Second, tilesAway: -2);
        f.Swing(Second);

        f.BreakUpTo(First, stages: 1);

        f.Ore(First).Should().BeGreaterThanOrEqualTo(6, "three veins of gold, two ore each");
        f.Ore(Second).Should().BeGreaterThanOrEqualTo(6, "helping once is taking part");
    }

    [Fact]
    public void AllFourStages_PayOnePlayer_TwelveVeins()
    {
        Fixture f = new();
        f.Enter(First, tilesAway: 2);

        f.BreakUpTo(First, MotherlodeStages.Count);

        f.Ore(First).Should().BeGreaterThanOrEqualTo(24);
        f.Standing().Should().BeFalse();
    }

    [Fact]
    public void TheSecondStage_WakesAPack_ThatComesOutHalfASecondLater()
    {
        Fixture f = new();
        f.Enter(First, tilesAway: 2);
        f.BreakUpTo(First, stages: 1);
        f.Step(TestWorld.TickRate);
        f.Monsters().Should().Be(0, "the first stage wakes nobody");

        f.BreakUpTo(First, stages: 2);
        f.Monsters().Should().Be(0, "the dust falls first");
        f.Step(TestWorld.TickRate);

        f.Monsters().Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void ASpentLode_GrowsBack_AfterTwentyHoursAndUnseen()
    {
        Fixture f = new();
        f.Enter(First, tilesAway: 2);
        f.BreakUpTo(First, MotherlodeStages.Count);

        f.Time.Advance(TimeSpan.FromHours(20) + TimeSpan.FromSeconds(1));
        f.Step(TestWorld.TickRate * 2);
        f.Standing().Should().BeFalse("someone still looks at it");

        f.Move(First, tilesAway: 200);
        f.Step(TestWorld.TickRate * 2);

        f.Standing().Should().BeTrue();
    }

    private sealed class Fixture
    {
        private readonly int _x;
        private readonly int _y;

        public Fixture()
        {
            this.World = TestWorld.Create(new RecordingOutboundSink(), d => d with
            {
                WorldId = "caverns",
                WorldKind = WorldKind.Dungeon,
                GeneratorKind = WorldGeneratorFactory.CavernKind,
                WorldSeed = Seed,
                Creatures = Still(),
                Economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", ShippedTreasure()))),
                Entropy = TestGameplayEntropy.Create(Seed),
                Time = this.Time,
            });
            (_x, _y) = FindLode();
        }

        public AuthoritativeWorld World { get; }

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public void Enter(ulong connection, int tilesAway)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("emberite_pickaxe"), 1, InstanceId: connection, Durability: 5000f));
            Vector2 at = this.PlaceBeside(tilesAway);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Digger{connection}", 100UL, default, at.X, at.Y, 100_000f, 100_000f, 0,
                InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(connection, hero).Status.Should().Be(OpStatus.Ok);
            this.Move(connection, tilesAway);
            this.Step(1);
        }

        public void Move(ulong connection, int tilesAway)
        {
            Vector2 at = this.PlaceBeside(tilesAway);
            this.World.Chunks.UpdateAroundPosition(at, chunkRadius: 2, evictionRadius: 16);
            this.World.Simulation.Entities.GetTransform(this.Hero(connection).Entity).Position = at;
        }

        public void Swing(ulong connection)
        {
            _ = this.World.TryHarvestProp(connection, _x, _y);
            this.Rest();
        }

        // Stops after the blow that broke the stage, before the next tick of rest.
        public void BreakUpTo(ulong connection, int stages)
        {
            for (int i = 0; i < 400 && this.Broken() < stages; i++)
            {
                this.Scatter();
                _ = this.World.TryHarvestProp(connection, _x, _y);
                if (this.Broken() >= stages)
                {
                    return;
                }

                this.Rest();
            }

            this.Broken().Should().BeGreaterThanOrEqualTo(stages);
        }

        // Long enough to win back the stamina of a swing.
        private void Rest() => this.Step(TestWorld.TickRate * 2);

        // The pack of an earlier stage would fell the digger, who is here to dig.
        private void Scatter()
        {
            ComponentPool<MonsterComponent> pool = this.World.Simulation.Entities.GetPool<MonsterComponent>();
            for (int i = pool.EntitySlots.Length - 1; i >= 0; i--)
            {
                this.World.Simulation.DespawnEntity(this.World.Simulation.Entities.GetEntity(pool.EntitySlots[i]));
            }
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public int Ore(ulong connection) =>
            this.Hero(connection).Inventory.CountItem(ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("gold_ore"));

        public bool Standing() =>
            this.World.Chunks.Props.TryGetPropAt(_x, _y, out MapProp prop) && !prop.Destructibility.IsDestroyed;

        public int Monsters() => this.World.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots.Length;

        private int Broken() =>
            this.World.Chunks.Props.TryGetPropAt(_x, _y, out MapProp prop) && !prop.Destructibility.IsDestroyed
                ? MotherlodeStages.Broken(prop.Destructibility.CurrentDurability, prop.Destructibility.MaxDurability)
                : MotherlodeStages.Count;

        private PlayerState Hero(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private Vector2 PlaceBeside(int tilesAway) => new((_x + tilesAway + 0.5f) * 32f, (_y + 0.5f) * 32f);

        private static string ShippedTreasure() =>
            File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "treasure.json"));

        // No wanderers above ground or below, so that every monster seen is one of a pack.
        private static CreatureContent Still()
        {
            CreatureContent loaded = TestCreatures.WithoutWanderers();
            SpawningConfig spawning = loaded.Spawning;
            return loaded with { Spawning = spawning with { Dungeon = (spawning.Dungeon ?? new DungeonSpawningConfig()) with { PlayerBudget = 0 } } };
        }

        // The first gold lode of the seed, found the way a server finds it.
        private static (int X, int Y) FindLode()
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
