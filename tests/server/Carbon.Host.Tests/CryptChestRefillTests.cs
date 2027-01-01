// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The crypt chest fills again after its warden dies (ADR-126).</summary>
public sealed class CryptChestRefillTests
{
    private const ulong Conn = 126UL;

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    [Fact]
    public void WardenDies_BeforeTwoHours_LeavesTheChestEmpty_AndAfterThem_FillsItAndSaysSo()
    {
        Fixture f = new();
        ChestState first = f.Seed();
        uint[] firstLoot = Fixture.Loot(first);
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(2) - TimeSpan.FromSeconds(1));

        f.WardenDies();

        f.Chest!.IsEmpty.Should().BeTrue();
        f.Notices.Should().Be(0);

        f.Time.Advance(TimeSpan.FromSeconds(1));
        f.WardenDies();
        f.Step(1);

        f.Chest!.IsEmpty.Should().BeFalse();
        f.Chest.FilledAtUnixMs.Should().Be(f.Time.GetUtcNow().ToUnixTimeMilliseconds());
        Fixture.Loot(f.Chest).Should().NotEqual(firstLoot, "the fill time is part of the roll");
        f.Notices.Should().Be(1);
    }

    [Fact]
    public void WardenDies_WithItemsStillInTheChest_LeavesThemAsTheyAre()
    {
        Fixture f = new();
        ChestState first = f.Seed();
        long filledAt = first.FilledAtUnixMs;
        uint[] loot = Fixture.Loot(first);
        f.Time.Advance(TimeSpan.FromHours(5));

        f.WardenDies();
        f.Step(1);

        Fixture.Loot(f.Chest!).Should().Equal(loot);
        f.Chest!.FilledAtUnixMs.Should().Be(filledAt);
        f.Notices.Should().Be(0);
    }

    [Theory]
    [InlineData("crypt_spider", 0)]
    [InlineData("crypt_warden", 30)]
    public void AnotherMonster_OrAWardenFarFromTheChest_FillsNothing(string monster, int tilesAway)
    {
        Fixture f = new();
        _ = f.Seed();
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(3));

        f.World.CryptRefill.OnMonsterDiedLocked(f.ArchetypeOf(monster), f.ChestCentre + new Vector2(tilesAway * 32f, 0f));

        f.Chest!.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void KillingTheWarden_InTheWorld_FillsTheChest()
    {
        Fixture f = new();
        _ = f.Seed();
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(3));

        f.KillByHand(f.SpawnWarden());

        f.Chest!.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void AWardenBledToDeathWithNoCasterInTheWorld_FillsTheChest()
    {
        Fixture f = new();
        _ = f.Seed();
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(3));
        Entity warden = f.SpawnWarden();
        f.World.Simulation.Entities.SetHealth(warden, new HealthComponent(0.5f, 100f));

        _ = f.World.StatusRules.Attach(warden);
        f.World.StatusRules.Apply(warden, "bleeding", StatusSource.None).Should().BeTrue();
        f.Step(90);

        f.World.Simulation.Entities.IsAlive(warden).Should().BeFalse();
        f.Chest!.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void AWardenKilledByLightning_FillsTheChest_AndPaysNothing()
    {
        WeatherRules storm = WeatherRules.LoadFromJson("""
            {
              "version": 1, "periodSeconds": 600, "clearPercent": 67, "rainPercent": 0, "thunderPercent": 33,
              "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
              "lightningMeanSeconds": 1, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 0
            }
            """);
        Fixture f = new(storm);
        _ = f.Seed();
        f.Empty();
        f.Time.Advance(TimeSpan.FromHours(3));
        while (storm.Resolve(f.Entropy.WeatherKey, f.Time.Now.ToUnixTimeSeconds() / 600) != WeatherKind.Thunder)
        {
            f.Time.Advance(TimeSpan.FromSeconds(600));
        }

        for (int i = 0; i < 300 && f.Sink.LightningWarnings.Count == 0; i++)
        {
            f.Step(1);
        }

        (ulong _, float x, float y, ulong _) = f.Sink.LightningWarnings[0];
        Entity warden = f.SpawnWarden();
        f.World.Simulation.Entities.SetHealth(warden, new HealthComponent(0.5f, 100f));
        for (int i = 0; i < 60 && f.World.Simulation.Entities.IsAlive(warden); i++)
        {
            // Held in the ring: a warden walks.
            ref Transform2D transform = ref f.World.Simulation.Entities.GetTransform(warden);
            transform = transform with { Position = new Vector2(x, y) };
            f.Step(1);
        }

        f.World.Simulation.Entities.IsAlive(warden).Should().BeFalse();
        f.Chest!.IsEmpty.Should().BeFalse();
        f.World.LyingLoot.Count.Should().Be(0);
    }

    [Fact]
    public async Task Deposit_IntoACryptChest_IsRefused()
    {
        Fixture f = new();
        _ = f.Seed();
        f.Empty();
        f.Hero.Inventory.SetSlot(1, new ItemSlot(362U, 1));
        (await f.RunAsync(f.World.Storage.SubmitChestOpenAsync(Conn, f.ChestX, f.ChestY, true)).ConfigureAwait(true))
            .Should().Be(OpStatus.Ok);

        OpStatus put = await f.RunAsync(f.World.Storage.SubmitChestTransferAsync(Conn, f.ChestX, f.ChestY, 0, new SlotTransfer(Take: false, BagSlot: 1, Quantity: 1, ExpectedItemId: 362)))
            .ConfigureAwait(true);

        put.Should().Be(OpStatus.Forbidden);
        f.Chest!.IsEmpty.Should().BeTrue();
        f.Hero.Inventory.CountItem(362U).Should().Be(1);
    }

    [Fact]
    public async Task Open_WhileTheWardenLives_SaysSoWithAStatusOfItsOwn()
    {
        Fixture f = new();
        _ = f.Seed();
        _ = f.SpawnWarden();

        (await f.RunAsync(f.World.Storage.SubmitChestOpenAsync(Conn, f.ChestX, f.ChestY, true)).ConfigureAwait(true))
            .Should().Be(OpStatus.Conflict);
    }

    private sealed class Fixture
    {
        private readonly CreatureContent _creatures = TestCreatures.WithoutWanderers();

        /// <param name="weather">A sky that strikes; the delver then stands away from the village, where lightning never falls.</param>
        public Fixture(WeatherRules? weather = null)
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
            GameEconomy economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", Read("treasure.json"))));
            this.Sink = new RecordingOutboundSink();
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                Economy = economy,
                Creatures = _creatures,
                Entropy = this.Entropy,
                Time = this.Time,
                Weather = weather,
                WorldKind = WorldKind.Overworld,
            });

            Vector2 spawn = this.World.DefaultSpawnWorldPosition + new Vector2(weather is null ? 0f : 300f * 32f, 0f);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Delver", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
                DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
            this.World.RefreshPlayerVisibility(Conn); // As the sign-in handler does.
            this.Step(1);
            this.ChestX = (int)MathF.Floor(spawn.X / 32f) + 2;
            this.ChestY = (int)MathF.Floor(spawn.Y / 32f);
            this.World.Chunks.Buildings.ForcePlaceStructure(this.ChestX, this.ChestY, StructureKind.CryptChest);
        }

        public AuthoritativeWorld World { get; }

        public GameplayEntropy Entropy { get; } = TestGameplayEntropy.Create(126UL);

        public RecordingOutboundSink Sink { get; }

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public int ChestX { get; }

        public int ChestY { get; }

        public Vector2 ChestCentre => new((this.ChestX + 0.5f) * 32f, (this.ChestY + 0.5f) * 32f);

        public int Notices => this.Sink.SystemNotices.Count(n => n.Kind == SystemNoticeKind.CryptChestRefilled);

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public ChestState? Chest =>
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY), out ChunkDelta? delta) &&
            delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(this.ChestX), Chunk2D.ToLocalCoord(this.ChestY), out ChestState? chest)
                ? chest
                : null;

        public static uint[] Loot(ChestState chest) =>
            [.. Enumerable.Range(0, ChestState.SlotCount).Select(i => ((uint)chest.GetSlot(i).ItemId << 16) | (uint)chest.GetSlot(i).Quantity)];

        public ChestState Seed()
        {
            this.World.CryptFill.SeedLocked(this.ChestX, this.ChestY);
            this.Chest.Should().NotBeNull();
            return this.Chest;
        }

        /// <summary>Takes everything out, as a looter leaves it.</summary>
        public void Empty()
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY), out ChunkDelta? delta).Should().BeTrue();
            delta!.Contents.SetChest(
                Chunk2D.ToLocalCoord(this.ChestX),
                Chunk2D.ToLocalCoord(this.ChestY),
                new ChestState { FilledAtUnixMs = this.Chest!.FilledAtUnixMs });
        }

        public ushort ArchetypeOf(string id) => _creatures.Catalog.Definitions[this.IndexOf(id)].ArchetypeId;

        public ushort IndexOf(string id)
        {
            for (int i = 0; i < _creatures.Catalog.Definitions.Length; i++)
            {
                if (_creatures.Catalog.Definitions[i].Id == id)
                {
                    return (ushort)i;
                }
            }

            throw new ArgumentException("no such monster", nameof(id));
        }

        public void WardenDies() => this.World.CryptRefill.OnMonsterDiedLocked(this.ArchetypeOf("crypt_warden"), this.ChestCentre);

        public Entity SpawnWarden()
        {
            ushort warden = this.IndexOf("crypt_warden");
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position + new Vector2(24f, 0f);
            ScaledMonsterStats stats = new MonsterScaling(_creatures.Spawning).Compute(0f, false, _creatures.Catalog.GetDefinition(warden));
            Entity monster = MonsterFactory.Spawn(this.World.Simulation, _creatures.Catalog,
                new MonsterBirth(warden, at, stats, _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask));
            this.Step(1);
            return monster;
        }

        public void KillByHand(Entity monster)
        {
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position + new Vector2(24f, 0f);
            for (int i = 0; i < 90 && this.World.Simulation.Entities.IsAlive(monster); i++)
            {
                ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(monster);
                transform = transform with { Position = at };
                this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(0.5f, 100f));
                this.World.Simulation.Entities.SetHealth(this.Hero.Entity, new HealthComponent(100f, 100f));
                _ = this.World.EnqueueAttackInput(Conn, 0UL, at, 0);
                this.Step(1);
            }

            this.World.Simulation.Entities.IsAlive(monster).Should().BeFalse();
        }

        public async Task<OpStatus> RunAsync(ValueTask<Carbon.Abstractions.World.WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }
    }
}
