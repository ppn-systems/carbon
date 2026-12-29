// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Abstractions.Configuration;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Host.Composition;
using Carbon.Infrastructure.Config;
using Carbon.Economy;
using Carbon.Economy.Fishing;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>Fishing through a real world (ADR-083): cast, wait, bite, reel, every way a cast breaks and every refusal.</summary>
public sealed partial class FishingWorldTests
{
    private const ulong Conn = 71UL;
    private const ulong PartnerConn = 72UL;
    private const int TickRate = 30;
    private const int WindowTicks = 45;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(s_configDir);
    // Dry tiles beside the pool, one per angler, so body separation never nudges a waiting fisher.
    private static readonly (int X, int Y)[] s_anglerTiles = [(0, 0), (1, 0), (-1, 0), (0, 2), (1, 2), (-1, 2), (0, 4), (1, 4)];
    private static readonly HashSet<uint> s_fishIds = [.. s_economy.Fishing!.Fish.ToArray().Select(x => x.ItemId)];

    [Fact]
    public async Task Reel_AfterTheBite_PutsOneFishInTheBagAndWearsTheRod()
    {
        Fixture f = new();
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        f.Cast().Should().Be(OpStatus.Ok);
        ulong castTick = f.World.CurrentTick;

        f.StepToBite();
        ((int)(f.World.CurrentTick - castTick)).Should().BeInRange(6 * TickRate, (12 * TickRate) + 1, "the wood rod waits 6 to 12 seconds");
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();
        f.LastStatus().Should().Be((FishingPhase.Fighting, 0U), "the strike starts a contest and names no fish");
        f.FishInBag().Should().Be(0);
        f.LandFish();

        (FishingPhase phase, uint itemId) = f.LastStatus();
        phase.Should().Be(FishingPhase.Caught);
        s_fishIds.Should().Contain(itemId);
        f.FishInBag().Should().Be(1);
        f.Slot(0).Durability.Should().Be(59f, "one successful reel wears the rod by one");
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.NotFound, "the cast is over");
        f.World.Players.TryGetByConnection(Conn, out PlayerState? fisher).Should().BeTrue();
        (await achievements.CountAsync(fisher!.SourceCharacter.Id, AchievementCounter.Fished).ConfigureAwait(true)).Should().Be(1U);
    }

    [Theory]
    [InlineData(2, "Ok slots[0:371x1 34:374x1] gold 0 diamonds 0 wallet 0 bag marked ground 0")]
    [InlineData(1, "Ok slots[0:371x1 35:374x1] gold 0 diamonds 0 wallet 0 bag marked ground 0")]
    [InlineData(0, "Ok slots[0:371x1] gold 0 diamonds 0 wallet 0 bag marked ground 1")]
    [InlineData(-1, "NotFound slots[] gold 0 diamonds 0 wallet 0 bag unmarked ground 0")]
    public void Reel_Table(int free, string expected)
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        if (free < 0)
        {
            PaymentPicture.Lock(f.World, f.Hero);
        }
        else
        {
            PaymentPicture.LeaveFree(f.Hero, free);
        }

        PaymentPicture picture = PaymentPicture.Take(f.Hero, f.Sink);

        OpStatus status = f.World.TryFishingReel(Conn);
        f.World.StepFixedTick();
        if (status == OpStatus.Ok)
        {
            f.LandFish();
        }

        $"{status} {picture.Read()} ground {f.World.GroundLootItemIds.Count()}".Should().Be(expected);
    }

    [Fact]
    public void Reel_WhenTheWaterHoldsAMap_DropsItAtTheFeet()
    {
        string treasure = File.ReadAllText(Path.Combine(s_configDir, "treasure.json"))
            .Replace("\"fishingMapChance\": 0.0012", "\"fishingMapChance\": 1", StringComparison.Ordinal);
        Fixture f = new(treasureJson: treasure);
        uint mapId = s_economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map");
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.LandFish();

        f.World.GroundLootItemIds.Should().Contain(mapId);
    }

    [Fact]
    public void Reel_BeforeTheBite_EndsTheCastWithoutAFish()
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(30);

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.Step(13 * TickRate);

        f.Statuses().Should().Equal(FishingPhase.Waiting, FishingPhase.Missed);
        f.FishInBag().Should().Be(0);
        f.Slot(0).Durability.Should().Be(60f);
    }

    [Theory]
    [InlineData(WindowTicks - 1, FishingPhase.Fighting)]
    [InlineData(WindowTicks, FishingPhase.Missed)]
    public async Task Reel_AtTheEdgeOfTheWindow_IsJudgedInServerTicks(int ticksAfterTheBite, FishingPhase expected)
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        f.Step(ticksAfterTheBite);

        // The queued form runs on the next tick, ticksAfterTheBite + 1 after the bite was signalled.
        ValueTask<WorldMutationOutcome> reel = f.World.SubmitFishingReelAsync(Conn);
        f.World.StepFixedTick();
        _ = await reel.ConfigureAwait(true);

        f.LastStatus().Phase.Should().Be(expected);
        f.FishInBag().Should().Be(0);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("hotbar")]
    [InlineData("hotbar_and_back")]
    [InlineData("rod_moved")]
    [InlineData("hit")]
    [InlineData("death")]
    [InlineData("leave")]
    [InlineData("trade")]
    public void Cast_BrokenOff_EndsWithoutAFish(string cause)
    {
        Fixture f = new(partner: cause == "trade");
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(5);

        switch (cause)
        {
            case "move":
                for (uint i = 0; i < 10; i++)
                {
                    f.World.EnqueueMoveInput(Conn, i + 1, new Vector2(0f, 1f), sprint: false);
                    f.World.StepFixedTick();
                }

                break;
            case "hotbar":
                f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
                break;
            case "hotbar_and_back":
                f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
                f.World.TrySelectHotbarSlot(Conn, 0).Should().Be(OpStatus.Ok);
                break;
            case "rod_moved":
                f.World.TryMoveInventorySlot(Conn, 0, 20, f.RodId).Should().Be(OpStatus.Ok);
                break;
            case "hit":
                f.SetHealth(f.Health() - 1f);
                break;
            case "death":
                f.Hero.IsDead = true;
                break;
            case "leave":
                f.World.LeaveWorld(Conn).Should().BeTrue();
                break;
            default:
                f.OpenTrade();
                break;
        }

        f.Step(1);
        f.Step(13 * TickRate);

        f.Statuses().Should().NotContain(FishingPhase.Bite).And.NotContain(FishingPhase.Caught);
        if (cause != "leave")
        {
            f.LastStatus().Phase.Should().Be(FishingPhase.Cancelled);
            f.World.TryFishingReel(Conn).Should().NotBe(OpStatus.Ok);
        }
        else
        {
            f.World.TryFishingReel(Conn).Should().Be(OpStatus.Forbidden);
        }

        f.Sink.SlotChanges.Should().NotContain(c => s_fishIds.Contains(c.ItemId));
    }

    [Theory]
    [InlineData("out_of_range", OpStatus.OutOfRange)]
    [InlineData("behind_a_wall", OpStatus.OutOfRange)]
    [InlineData("land", OpStatus.Invalid)]
    [InlineData("no_rod", OpStatus.Forbidden)]
    [InlineData("dead", OpStatus.Forbidden)]
    [InlineData("trading", OpStatus.Forbidden)]
    public async Task Cast_Refused_ChangesNothing(string why, OpStatus expected)
    {
        Fixture f = new(partner: why == "trading");
        int tileX = f.WaterX;
        switch (why)
        {
            case "out_of_range":
                tileX = f.StandX + 7;
                break;
            case "behind_a_wall":
                f.SetTile(f.StandX + 1, f.StandY, BiomeKind.AlpinePeaks, solid: true);
                break;
            case "land":
                tileX = f.StandX + 1;
                break;
            case "no_rod":
                f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
                break;
            case "dead":
                f.Hero.IsDead = true;
                break;
            case "trading":
                f.OpenTrade();
                break;
            default:
                break;
        }

        ValueTask<WorldMutationOutcome> cast = f.World.SubmitFishingCastAsync(Conn, tileX, f.StandY);
        f.World.StepFixedTick();

        (await cast.ConfigureAwait(true)).Status.Should().Be(expected);
        f.Sink.FishingStatuses.Should().BeEmpty();
        f.Hero.Fishing.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Cast_WhileOneRuns_IsRefusedAndTheFirstPaysOnce()
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.World.TryFishingCast(Conn, f.WaterX + 1, f.StandY).Should().Be(OpStatus.Conflict);
        f.StepToBite();

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Conflict, "a press during the contest reels nothing");
        f.World.TryFishingCast(Conn, f.WaterX, f.StandY).Should().Be(OpStatus.Conflict);
        f.Step(1);
        f.LandFish();
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.NotFound);
        f.Step(13 * TickRate);

        f.Statuses().Should().Equal(FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Fighting, FishingPhase.Caught);
        f.FishInBag().Should().Be(1);
    }

    [Fact]
    public void Statuses_BeforeTheReel_CarryNoFishAndNoWait()
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.Sink.FishingStatuses.Should().Equal(
            (Conn, FishingPhase.Waiting, f.WaterX, f.StandY, 0U),
            (Conn, FishingPhase.Bite, f.WaterX, f.StandY, 0U));
        f.Sink.SlotChanges.Should().BeEmpty();
    }

    [Fact]
    public void Reel_WithAFullBag_DropsTheFishForTheFisherAlone()
    {
        Fixture f = new(fillBag: true);
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.LandFish();

        (FishingPhase phase, uint itemId) = f.LastStatus();
        phase.Should().Be(FishingPhase.Caught);
        f.FishInBag().Should().Be(0);
        f.Sink.Spawns.Should().Contain(s => s.Snapshot.Kind == EntityKind.LootDrop &&
            s.Snapshot.ArchetypeId == itemId && s.Snapshot.LootOwnerNetworkId == f.HeroNetworkId);
    }

    [Fact]
    public void StepFixedTick_WithWaitingFishers_StaysWithinTheTickAllocationBudget()
    {
        // A minute-long wait, so every cast is still waiting through both measured windows.
        string longWait = File.ReadAllText(Path.Combine(s_configDir, FishingTable.FileName))
            .Replace("\"minWaitSeconds\": 6, \"maxWaitSeconds\": 12", "\"minWaitSeconds\": 60, \"maxWaitSeconds\": 60", StringComparison.Ordinal);
        // The recording sink allocates on every push, so the measured world gets the one that drops everything.
        Fixture f = new(fishingJson: longWait, anglers: 8, sink: new TestSinks());
        // Past the world's own warm-up (streaming, first spawns) before anyone casts.
        f.Step(1800);
        foreach (ulong connection in f.Anglers)
        {
            f.World.TryFishingCast(connection, f.WaterX, f.StandY).Should().Be(OpStatus.Ok);
        }

        f.Step(60);
        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 0, _ => f.World.StepFixedTick());

        foreach (ulong connection in f.Anglers)
        {
            f.World.Players.TryGetByConnection(connection, out PlayerState? angler).Should().BeTrue();
            angler!.Fishing.Phase.Should().Be(FishingPhase.Waiting, "every cast is still waiting");
        }
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick, $"idle fishers must not allocate per tick ({window})");
    }

    [Fact]
    public async Task ConfigSync_NeverAdvertisesOrServesTheFishingTable()
    {
        GameConfigStore store = GameConfigStore.Load(s_configDir, ContentStep.ServerOnlyDocuments);

        using ConfigManifestChangedEvent manifest = store.CreateManifest();
        manifest.Documents.Select(static d => d.Name).Should().Contain("food").And.NotContain("fishing", "bite weights and timings never reach a client (ADR-083 D3)");

        using FetchConfigDocuments request = new() { ManifestVersion = manifest.ManifestVersion, Names = ["fishing"] };
        ConfigRequestStatus status = await store.HandleFetchConfigDocumentsAsync(request, (_, _) => ValueTask.CompletedTask, CancellationToken.None).ConfigureAwait(true);

        status.Should().Be(ConfigRequestStatus.UnknownName);
    }

    private sealed partial class Fixture
    {
        public Fixture(bool partner = false, bool fillBag = false, string? fishingJson = null, int anglers = 1, TestSinks? sink = null, string? treasureJson = null, ICodexStore? codexStore = null)
        {
            GameEconomy economy = fishingJson is null && treasureJson is null
                ? s_economy
                : LoadEconomy(fishingJson ?? File.ReadAllText(Path.Combine(s_configDir, "fishing.json")), treasureJson);
            this.RodId = (ushort)economy.ItemRules.ItemCatalog.ResolveId("wood_rod");
            this.Sink = new RecordingOutboundSink();
            this.World = TestWorld.Create(sink ?? this.Sink, d => d with
            {
                TickRate = TickRate,
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(83UL),
                CodexStore = codexStore ?? d.CodexStore,
            });

            // A strip of open ground with a pool three tiles east of the fisher, at spawn (a safe zone without monsters).
            this.StandX = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);
            this.StandY = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);
            for (int y = this.StandY - 1; y <= this.StandY + 4; y++)
            {
                for (int x = this.StandX - 1; x <= this.StandX + 8; x++)
                {
                    bool water = x >= this.StandX + 3 && y <= this.StandY + 1;
                    this.SetTile(x, y, water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, solid: false);
                }
            }

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(this.RodId, 1, InstanceId: 1, Durability: 60f));
            bag.SetSlot(1, new ItemSlot(StarterGameCatalog.WoodAxe, 1, InstanceId: 2, Durability: 80f));
            if (fillBag)
            {
                uint wood = economy.ItemRules.ItemCatalog.ResolveId("wood_log");
                for (int i = 2; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    bag.SetSlot(i, new ItemSlot(wood, 99));
                }
            }

            List<ulong> connections = [];
            for (int i = 0; i < anglers; i++)
            {
                ulong connection = i == 0 ? Conn : 500UL + (ulong)i;
                connections.Add(connection);
                ulong networkId = this.Enter(connection, $"Angler{i}", bag, s_anglerTiles[i]);
                if (i == 0)
                {
                    this.HeroNetworkId = networkId;
                }
            }

            this.Anglers = connections;
            if (partner)
            {
                this.PartnerNetworkId = this.Enter(PartnerConn, "Partner", new InventoryContainer(PlayerInventoryLayout.TotalCapacity), (-1, 1));
            }

            this.World.StepFixedTick();
        }

        public AuthoritativeWorld World { get; }

        public RecordingOutboundSink Sink { get; }

        public ushort RodId { get; }

        public int StandX { get; }

        public int StandY { get; }

        public int WaterX => this.StandX + 3;

        public ulong HeroNetworkId { get; }

        public ulong PartnerNetworkId { get; private set; }

        public IReadOnlyList<ulong> Anglers { get; }

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public OpStatus Cast() => this.World.TryFishingCast(Conn, this.WaterX, this.StandY);

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        /// <summary>A second player comes into the world where the partner stands.</summary>
        public void Join() =>
            this.PartnerNetworkId = this.Enter(PartnerConn, "Partner", new InventoryContainer(PlayerInventoryLayout.TotalCapacity), (-1, 1));

        /// <summary>Puts the partner <paramref name="tilesWest"/> tiles west of where they stand by the fisher.</summary>
        public void MovePartner(int tilesWest)
        {
            this.World.Players.TryGetByConnection(PartnerConn, out PlayerState? partner).Should().BeTrue();
            this.World.Simulation.Entities.GetTransform(partner!.Entity).Position =
                new Vector2((this.StandX - 1 - tilesWest + 0.5f) * 32f, (this.StandY + 1.5f) * 32f);
        }

        /// <summary>Wins the contest that the strike started, and lets the tick send its end.</summary>
        public void LandFish()
        {
            this.World.LandFish(Conn);
            this.World.StepFixedTick();
        }

        public void StepToBite()
        {
            for (int i = 0; i < 13 * TickRate; i++)
            {
                this.World.StepFixedTick();
                if (this.Sink.FishingStatuses.Any(s => s.Phase == FishingPhase.Bite))
                {
                    return;
                }
            }

            throw new InvalidOperationException("nothing bit within 13 seconds");
        }

        public IEnumerable<FishingPhase> Statuses() => this.Sink.FishingStatuses.Select(s => s.Phase);

        public (FishingPhase Phase, uint ItemId) LastStatus()
        {
            (ulong _, FishingPhase phase, int _, int _, uint itemId) = this.Sink.FishingStatuses[^1];
            return (phase, itemId);
        }

        public int FishInBag()
        {
            int total = 0;
            foreach (FishSpec fish in s_economy.Fishing!.Fish)
            {
                total += this.Hero.Inventory.CountItem(fish.ItemId);
            }

            return total;
        }

        public ItemSlot Slot(int index) => this.Hero.Inventory.GetSlot(index);

        public float Health() => this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Current;

        public void SetHealth(float value)
        {
            float max = this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Max;
            this.World.Simulation.Entities.SetHealth(this.Hero.Entity, new Carbon.Simulation.ECS.Components.HealthComponent(value, max));
        }

        public void OpenTrade()
        {
            _ = this.World.PlayerTrade.SubmitTradeRequestAsync(Conn, this.PartnerNetworkId).AsTask();
            this.World.StepFixedTick();
            _ = this.World.PlayerTrade.SubmitTradeRespondAsync(PartnerConn, this.HeroNetworkId, accept: true).AsTask();
            this.World.StepFixedTick();
        }

        public void SetTile(int x, int y, BiomeKind biome, bool solid)
        {
            float elevation = biome == BiomeKind.ShallowWater ? WaterDepth.ToElevation(0.02f) : 0.5f;
            this.World.Chunks.LayTile(x, y, new MapTile(biome, elevation, 0.5f, 0.5f, solid, 0));
        }

        private ulong Enter(ulong connection, string name, InventoryContainer bag, (int X, int Y) offset)
        {
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                name,
                Power: 100UL,
                Look: default,
                PositionX: (this.StandX + offset.X + 0.5f) * 32f,
                PositionY: (this.StandY + offset.Y + 0.5f) * 32f,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: ManualClock.DefaultStart,
                Flags: CharacterTraits.StarterLoadoutGranted);
            EnterWorldOutcome entered = this.World.TryEnterWorld(connection, hero);
            entered.Status.Should().Be(OpStatus.Ok);
            return entered.PlayerNetworkId;
        }

        private static GameEconomy LoadEconomy(string fishingJson, string? treasureJson) =>
            GameEconomy.Load(ShippedDocuments.With(("fishing.json", fishingJson), ("treasure.json", treasureJson)));
    }
}
