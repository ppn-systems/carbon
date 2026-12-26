// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Economy.Loot;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-031: a dying player's gold penalty becomes ground piles (ADR-019 entities) reserved for them for
/// <c>deathPenalty.ownerProtectionSeconds</c>, then free for anyone.
/// </summary>
public sealed class DeathGoldDropTests
{
    private const ushort TickRate = 30;
    private const ulong DeathTick = 5_000UL;
    private const ulong ProtectionTicks = 120UL * TickRate; // shipped deathPenalty.ownerProtectionSeconds
    private const float PickupRangeSq = 84f * 84f;

    [Fact]
    public void DropDeathGold_Level20With5000Gold_DebitsExactlyTheGoldLyingOnTheGround()
    {
        Harness h = new();
        h.Victim.Wallet.Restore(5_000L, 7L, 0UL);

        long dropped = h.Commerce.DropDeathGold(h.Victim, Vector2.Zero, victimStage: 20);

        dropped.Should().Be(500L, "10% of 5,000 lies between the floor (40) and the cap (600) at level 20");
        h.Victim.Wallet.Gold.Should().Be(4_500L);
        h.Victim.Wallet.Diamonds.Should().Be(7L, "diamonds are never dropped");
        List<GroundDrop> piles = h.GoldPiles();
        piles.Should().HaveCount(2, "500 gold at 250 per pile is two piles");
        piles.Sum(p => p.CurrencyAmount).Should().Be(dropped, "the debit equals the coins dropped: nothing is created or destroyed");
        piles.Should().OnlyContain(p => p.OwnerCharacterId == h.Victim.Session.CharacterId && p.ProtectedUntilTick == DeathTick + ProtectionTicks);
        h.Outbound.Pending.WalletSyncs.Should().ContainSingle(w => w.ConnectionId == h.Victim.Session.ConnectionId && w.Gold == 4_500L);
    }

    [Theory]
    [InlineData("rock")]
    [InlineData("wall")]
    [InlineData("corner")]
    [InlineData("cliff")]
    public void DropDeathGold_BesideWhatTheBodyCouldNotStepTo_LaysNoPileThere(string beside)
    {
        Harness h = new();
        HashSet<(int X, int Y)> closed = h.Close(beside);

        for (int death = 0; death < 64; death++)
        {
            (long dropped, Vector2[] piles) = h.Die(death);

            piles.Select(TileOf).Should().NotContain(t => closed.Contains(t), "death {0} beside {1}", death, beside);
            dropped.Should().BeGreaterThan(0L);
            (5_000L - h.Victim.Wallet.Gold).Should().Be(dropped);
        }
    }

    [Theory]
    [InlineData("open")]
    [InlineData("deep water")]
    [InlineData("bridge")]
    public void DropDeathGold_WhereTheBodyCouldStepEverywhere_LaysEveryPileWhereItWasThrown(string ground)
    {
        Harness open = new();
        Harness h = new();
        h.Surround(ground);

        for (int death = 0; death < 64; death++)
        {
            h.Die(death).Piles.Should().Equal(open.Die(death).Piles, "death {0} on {1}", death, ground);
        }
    }

    [Fact]
    public void DropDeathGold_OnOpenGround_ScattersAsItAlwaysDid()
    {
        Harness h = new();

        h.Die(0).Piles.Select(p => $"{p.X:F3} {p.Y:F3}").Should().Equal(s_openGroundPiles);
    }

    private static readonly string[] s_openGroundPiles = ["286.129 274.789", "268.175 256.318"];

    private static (int X, int Y) TileOf(Vector2 position) => ((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f));

    [Fact]
    public void DropDeathGold_Level1_DropsCappedShare()
    {
        Harness h = new();
        h.Victim.Wallet.Restore(5_000L, 0L, 0UL);

        h.Commerce.DropDeathGold(h.Victim, Vector2.Zero, victimStage: 1).Should().Be(30L, "deathPenalty.minLevel is 1, so a level-1 death drops 10% capped at 30 gold per level");

        h.Victim.Wallet.Gold.Should().Be(4_970L);
        h.GoldPiles().Should().ContainSingle();
    }

    [Fact]
    public void DeathGoldPile_Bystander_CanOnlyTakeItAfterTheOwnerWindow()
    {
        Harness h = new();
        h.Victim.Wallet.Restore(1_000L, 0L, 0UL);
        long dropped = h.Commerce.DropDeathGold(h.Victim, Vector2.Zero, victimStage: 20);
        dropped.Should().Be(100L);
        ulong[] ids = h.GoldPileIds();

        h.Tick = DeathTick + ProtectionTicks - 1UL;
        ids.Should().OnlyContain(id => !h.Pickup.TryPickup(h.Bystander, id, PickupRangeSq), "the dead player has priority during the window");
        h.Bystander.Wallet.Gold.Should().Be(0L);

        h.Tick = DeathTick + ProtectionTicks;
        ids.Should().OnlyContain(id => h.Pickup.TryPickup(h.Bystander, id, PickupRangeSq), "after the window anyone may loot it, like monster coins");
        h.Bystander.Wallet.Gold.Should().Be(dropped);
        h.Victim.Wallet.Gold.Should().Be(900L);
    }

    [Fact]
    public void DeathGoldPile_Owner_CanTakeItBackDuringTheWindow()
    {
        Harness h = new();
        h.Victim.Wallet.Restore(1_000L, 0L, 0UL);
        _ = h.Commerce.DropDeathGold(h.Victim, Vector2.Zero, victimStage: 20);

        h.Tick = DeathTick + 30UL;
        h.GoldPileIds().Should().OnlyContain(id => h.Pickup.TryPickup(h.Victim, id, PickupRangeSq));

        h.Victim.Wallet.Gold.Should().Be(1_000L, "the owner recovers exactly what they dropped");
    }

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(5_000UL);

        public Harness()
        {
            this.World = new ChunkWorld2D(new ProceduralWorldGenerator(42UL), tileSize: 32f);
            _ = this.World.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
            for (int y = 4; y <= 12; y++)
            {
                for (int x = 4; x <= 12; x++)
                {
                    this.Lay(x, y, BiomeKind.LushPlains, solid: false, height: 1);
                }
            }

            GameEconomy economy = KillLootPickupTests.AlwaysGoldEconomy;
            WorldTables tables = TestTables.Of(economy.ItemRules, economy);
            GroundLootRig loot = new(this.Simulation, tables, _ids, this.Clock, this.World);
            this.GroundLoot = loot.Drops;
            this.Book = loot.Book;
            this.Inventory = new InventoryService(
                this.Simulation,
                new BuildingGrid(TestStructures.Shipped, PieceListeners.None),
                32f,
                TestGameplayEntropy.Create(1UL),
                tables,
                this.Clock,
                (_, _, _) => false,
                this.GroundLoot,
                _ => { },
                30);
            this.Pickup = new GroundLootPickupService(
                this.Simulation,
                loot.Book,
                loot.Walkover,
                this.Clock,
                static (_, _) => true,
                new BagPickup(tables, loot.Book, new BagReplicator(this.Outbound), new RecordingCharacterChanges(), static _ => false, static (_, _) => { }),
                new WalletPickup(loot.Book, new BagReplicator(this.Outbound), this.Clock, new RecordingCharacterChanges(), LonePartyGold.Create(this.Simulation, new RecordingCharacterChanges(), new BagReplicator(this.Outbound), this.Clock)));
            this.Commerce = new EconomyService(TestGameplayEntropy.Create(42UL), TickRate, tables, this.Clock, this.GroundLoot, new BagReplicator(this.Outbound));
            this.Victim = this.CreatePlayer(1UL, 900UL, "Victim");
            this.Bystander = this.CreatePlayer(2UL, 901UL, "Bystander");
        }

        public WorldTickClock Clock { get; } = TestClock.At(DeathTick);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public WorldSimulation Simulation { get; } = new();

        public OutboundTickBuffer Outbound { get; } = new();

        public GroundLootService GroundLoot { get; }

        public GroundLootBook Book { get; }

        public InventoryService Inventory { get; }

        public GroundLootPickupService Pickup { get; }

        public EconomyService Commerce { get; }

        public PlayerState Victim { get; }

        public PlayerState Bystander { get; }

        public ChunkWorld2D World { get; }

        // The body stands in the middle of tile (8, 8).
        private static readonly Vector2 s_body = new(8.5f * 32f, 8.5f * 32f);

        // Makes some of the tiles around the body ones it cannot step to, and returns them.
        public HashSet<(int X, int Y)> Close(string beside)
        {
            (int X, int Y)[] tiles = beside switch
            {
                "corner" => [(9, 8), (8, 9)],
                _ => [(9, 7), (9, 8), (9, 9)],
            };
            foreach ((int x, int y) in tiles)
            {
                switch (beside)
                {
                    case "rock":
                        this.Lay(x, y, BiomeKind.LushPlains, solid: true, height: 1);
                        break;
                    case "cliff":
                        this.Lay(x, y, BiomeKind.LushPlains, solid: false, height: 0);
                        break;
                    default:
                        this.World.Buildings.ForcePlaceStructure(x, y, StructureKind.StoneWall);
                        break;
                }
            }

            return beside == "corner" ? [(9, 8), (8, 9), (9, 9)] : [.. tiles];
        }

        public void Surround(string ground)
        {
            for (int y = 7; y <= 9; y++)
            {
                for (int x = 7; x <= 9; x++)
                {
                    if (ground == "deep water")
                    {
                        this.Lay(x, y, BiomeKind.DeepOcean, solid: false, height: 1);
                    }
                    else if (ground == "bridge" && x < 9)
                    {
                        this.Lay(x, y, BiomeKind.ShallowWater, solid: false, height: 0);
                    }
                }
            }

            if (ground == "bridge")
            {
                this.World.Buildings.ForcePlaceStructure(8, 8, StructureKind.WoodBridge);
                this.Lay(7, 8, BiomeKind.ShallowWater, solid: false, height: 0);
            }
        }

        // One death of a full purse, each at a tick of its own.
        public (long Dropped, Vector2[] Piles) Die(int death)
        {
            this.Tick = DeathTick + (ulong)death;
            this.Victim.Wallet.Restore(5_000L, 0L, 0UL);
            HashSet<ulong> before = [.. this.GoldPileIds()];
            long dropped = this.Commerce.DropDeathGold(this.Victim, s_body, victimStage: 20);
            List<Vector2> piles = [];
            long lying = 0L;
            foreach (ulong id in this.GoldPileIds().Where(id => !before.Contains(id)))
            {
                this.Book.TryGet(id, out GroundDrop drop).Should().BeTrue();
                this.Simulation.TryGetEntityByNetworkId(id, out Entity entity).Should().BeTrue();
                piles.Add(this.Simulation.Entities.GetTransform(entity).Position);
                lying += drop.CurrencyAmount;
            }

            lying.Should().Be(dropped, "the sum is what the purse lost");
            return (dropped, [.. piles]);
        }

        private void Lay(int x, int y, BiomeKind biome, bool solid, byte height) =>
            this.World.LayTile(x, y, new MapTile(biome, 0.4f, 0.5f, 0.5f, solid, 0, height));

        public ulong[] GoldPileIds() =>
            [.. this.LootIds().Where(id => this.Book.TryGet(id, out GroundDrop e) && e.Currency == CurrencyKind.Gold)];

        public List<GroundDrop> GoldPiles() =>
            [.. this.GoldPileIds().Select(id => this.Book.TryGet(id, out GroundDrop e) ? e : default)];

        // Every id the harness gives goes to loot.
        private IEnumerable<ulong> LootIds()
        {
            for (ulong id = 5_001UL; id <= _ids.Last; id++)
            {
                yield return id;
            }
        }

        private PlayerState CreatePlayer(ulong connectionId, ulong networkId, string name)
        {
            ConnectedPlayerSession session = new(connectionId, Guid.NewGuid(), Guid.NewGuid(), name, networkId, 0, 0);
            CharacterRecord character = new(session.CharacterId, session.AccountId, name, 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            return new PlayerState(session, this.Simulation.SpawnNetworkEntity(networkId, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        }
    }
}
