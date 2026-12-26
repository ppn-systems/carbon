// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Entities;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Items.Systems;
using Carbon.Maps.Building;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Xunit;
using Carbon.Economy.Loot;

namespace Carbon.Host.Tests;

/// <summary>ADR-019: kill loot (items, gold, diamonds) drops on the ground, reserved for the killer for a while.</summary>
public sealed class KillLootPickupTests
{
    private const ushort TickRate = 30;
    private const ulong KillTick = 1_000UL;
    private const ulong ProtectionTicks = 60UL * TickRate;
    private const ulong LifetimeTicks = 180UL * TickRate;
    private const float PickupRangeSq = 84f * 84f;

    /// <summary>The shipped economy with a guaranteed gold drop, so every kill drops a gold pile.</summary>
    private static readonly GameEconomy s_alwaysGold = LoadShippedEconomy(json => json.Replace("\"dropChancePercent\": 70", "\"dropChancePercent\": 100", StringComparison.Ordinal));

    /// <summary>Gets the shipped economy with a guaranteed gold drop.</summary>
    internal static GameEconomy AlwaysGoldEconomy => s_alwaysGold;

    [Fact]
    public void TryRollLoot_Kill_SpawnsAGoldPileAndDoesNotCreditTheWallet()
    {
        Harness h = new();

        h.Kill().Should().BeTrue();

        h.Killer.Wallet.Gold.Should().Be(0L, "kill gold now lies on the ground until it is picked up");
        h.Killer.Wallet.Sequence.Should().Be(0UL);
        h.Outbound.Pending.WalletSyncs.Should().BeEmpty("nothing was credited, so there is no balance to sync");
        GroundDrop gold = h.SingleGoldPile();
        gold.CurrencyAmount.Should().BePositive();
        gold.OwnerCharacterId.Should().Be(h.Killer.Session.CharacterId);
        gold.OwnerNetworkId.Should().Be(h.Killer.Session.PlayerNetworkId);
        gold.ProtectedUntilTick.Should().Be(KillTick + ProtectionTicks, "groundLoot.ownerProtectionSeconds is 60 at 30 Hz");
        gold.LifetimeTicks.Should().Be(LifetimeTicks, "groundLoot.killLootLifetimeSeconds is 180 at 30 Hz");
    }

    [Fact]
    public void TryRollLoot_Kill_ItemStacksAreReservedForTheKillerToo()
    {
        Harness h = new();

        h.Kill().Should().BeTrue();

        List<GroundDrop> items = [.. h.Entries().Where(e => !e.IsCurrency)];
        items.Should().NotBeEmpty("the slime table has a guaranteed drop");
        items.Should().OnlyContain(e => e.OwnerCharacterId == h.Killer.Session.CharacterId && e.LifetimeTicks == LifetimeTicks);
    }

    [Fact]
    public void TryPickup_OwnerDuringProtection_CreditsTheWalletAndQueuesAWalletSync()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, GroundDrop gold) = h.SingleGoldPileWithId();
        h.Tick = KillTick + 30UL;

        h.Pickup.TryPickup(h.Killer, goldId, PickupRangeSq).Should().BeTrue();

        h.Killer.Wallet.Gold.Should().Be(gold.CurrencyAmount);
        h.Outbound.Pending.WalletSyncs.Should().ContainSingle().Which.Should().Be(
            new OutboundWalletSync(h.Killer.Session.ConnectionId, gold.CurrencyAmount, 0L, h.Killer.Wallet.Sequence));
        h.DirtyMarks[h.Killer].Should().Be(1, "the new balance must be persisted");
        h.Book.TryGet(goldId, out _).Should().BeFalse("the whole pile was taken");
    }

    [Fact]
    public void TryPickup_OtherPlayerDuringProtection_IsRefusedThenAllowedAfterIt()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, GroundDrop gold) = h.SingleGoldPileWithId();

        h.Tick = KillTick + ProtectionTicks - 1UL;
        h.Pickup.TryPickup(h.Bystander, goldId, PickupRangeSq).Should().BeFalse("the killer still owns the pile");
        h.Bystander.Wallet.Gold.Should().Be(0L);
        h.Outbound.Pending.WalletSyncs.Should().BeEmpty();
        h.Book.TryGet(goldId, out _).Should().BeTrue();

        h.Tick = KillTick + ProtectionTicks;
        h.Pickup.TryPickup(h.Bystander, goldId, PickupRangeSq).Should().BeTrue("protection is over, anyone may take it");
        h.Bystander.Wallet.Gold.Should().Be(gold.CurrencyAmount);
        h.Killer.Wallet.Gold.Should().Be(0L);
    }

    [Fact]
    public void TryPickup_OtherPlayerDuringProtection_CannotTakeTheKillItemStacks()
    {
        Harness h = new();
        h.Kill();
        ulong itemId = h.Ids().First(id => h.Book.TryGet(id, out GroundDrop e) && !e.IsCurrency);
        h.Tick = KillTick + 30UL;

        h.Pickup.TryPickup(h.Bystander, itemId, PickupRangeSq).Should().BeFalse();
        h.Bystander.Inventory.Slots.ToArray().Should().OnlyContain(s => s.IsEmpty);

        h.Pickup.TryPickup(h.Killer, itemId, PickupRangeSq).Should().BeTrue();
    }

    [Fact]
    public void TryPickup_KillerReconnectsDuringProtection_KeepsTheReservation()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, GroundDrop gold) = h.SingleGoldPileWithId();
        h.Tick = KillTick + 300UL;

        PlayerState reconnected = h.ReconnectKiller();

        reconnected.Session.PlayerNetworkId.Should().NotBe(h.Killer.Session.PlayerNetworkId, "a reconnect gets a new entity");
        h.Pickup.TryPickup(h.Bystander, goldId, PickupRangeSq).Should().BeFalse("the reservation survives the owner's reconnect");
        h.Pickup.TryPickup(reconnected, goldId, PickupRangeSq).Should().BeTrue("the reservation is keyed by character, not network id");
        reconnected.Wallet.Gold.Should().Be(gold.CurrencyAmount);
    }

    [Fact]
    public void TryGetSpawnIdentity_OwnerReconnectedOrOffline_ReplicatesTheCurrentOrLastKnownNetworkId()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, _) = h.SingleGoldPileWithId();
        ulong killedAs = h.Killer.Session.PlayerNetworkId;

        _ = h.OnlineNetworkIds.Remove(h.Killer.Session.CharacterId);
        h.Identity.TryResolve(goldId, out SpawnIdentity offline).Should().BeTrue();
        offline.LootOwnerNetworkId.Should().Be(killedAs, "an offline owner keeps the pile locked for everyone else");

        PlayerState reconnected = h.ReconnectKiller();
        h.Identity.TryResolve(goldId, out SpawnIdentity online).Should().BeTrue();
        online.LootOwnerNetworkId.Should().Be(reconnected.Session.PlayerNetworkId, "the reconnected owner's client must see the pile as its own");
    }

    [Fact]
    public void CollectNearbyGroundLoot_ProtectedPile_IsAutoCollectedOnlyByTheOwner()
    {
        Harness h = new();
        h.Kill();
        (_, GroundDrop gold) = h.SingleGoldPileWithId();
        h.Tick = KillTick + 30UL;

        h.Pickup.CollectNearbyGroundLoot(h.Bystander, Vector2.Zero);
        h.Bystander.Wallet.Gold.Should().Be(0L, "auto-collect follows the same ownership rule as a manual pickup");

        h.Pickup.CollectNearbyGroundLoot(h.Killer, Vector2.Zero);
        h.Killer.Wallet.Gold.Should().Be(gold.CurrencyAmount);
    }

    [Fact]
    public void LootExpirationSystem_KillLoot_DespawnsAt180Seconds()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, _) = h.SingleGoldPileWithId();
        h.Simulation.TryGetEntityByNetworkId(goldId, out Entity pile).Should().BeTrue();
        h.Simulation.Entities.GetComponent<LootDropComponent>(pile).DespawnAtTick.Should().Be(KillTick + LifetimeTicks);
        LootExpirationSystem expiry = new();

        expiry.Update(h.Simulation, new FixedTickArgs(KillTick + LifetimeTicks - 1UL, 1f / TickRate, 0d));
        h.Simulation.Entities.IsAlive(pile).Should().BeTrue("the pile lies 180 s, not 120 s");

        expiry.Update(h.Simulation, new FixedTickArgs(KillTick + LifetimeTicks, 1f / TickRate, 0d));
        h.Simulation.Entities.IsAlive(pile).Should().BeFalse();
        h.Book.ForgetDeadStacks();
        h.Book.TryGet(goldId, out _).Should().BeFalse();
    }

    [Fact]
    public void TryGetSpawnIdentity_ProtectedGoldPile_ReplicatesCurrencyOwnerAndProtectionLeft()
    {
        Harness h = new();
        h.Kill();
        (ulong goldId, GroundDrop gold) = h.SingleGoldPileWithId();
        h.Tick = KillTick + (10UL * TickRate);

        h.Identity.TryResolve(goldId, out SpawnIdentity identity).Should().BeTrue();

        identity.Kind.Should().Be(EntityKind.LootDrop);
        identity.LootCurrency.Should().Be(LootCurrency.Gold);
        identity.LootCount.Should().Be((int)gold.CurrencyAmount);
        identity.LootOwnerNetworkId.Should().Be(h.Killer.Session.PlayerNetworkId);
        identity.LootProtectionMs.Should().Be(50_000U);

        h.Tick = KillTick + ProtectionTicks;
        h.Identity.TryResolve(goldId, out identity).Should().BeTrue();
        identity.LootOwnerNetworkId.Should().Be(0UL, "nobody owns it any more");
        identity.LootProtectionMs.Should().Be(0U);
    }

    [Fact]
    public void Spawn_PlayerDropNextToAProtectedKillStack_DoesNotMergeIntoIt()
    {
        Harness h = new();
        h.Kill();
        GroundDrop killStack = h.Entries().First(e => !e.IsCurrency);
        int before = h.Book.Count;

        h.GroundLoot.Spawn(Vector2.Zero, killStack.Item with { Quantity = 1 });

        h.Book.Count.Should().Be(before + 1, "a free drop must not top up, and so unlock, a reserved stack");
    }

    [Fact]
    public void LoadFromJson_GroundLootProtectionLongerThanLifetime_IsRejected()
    {
        string json = File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, GameEconomy.EconomyFile));
        EconomyConfig.LoadFromJson(json).GroundLoot.Should().Be(new GroundLootConfig { OwnerProtectionSeconds = 60, KillLootLifetimeSeconds = 180 });

        Action invalid = () => EconomyConfig.LoadFromJson(json.Replace("\"ownerProtectionSeconds\": 60", "\"ownerProtectionSeconds\": 600", StringComparison.Ordinal));

        invalid.Should().Throw<InvalidDataException>().WithMessage("*groundLoot*");
    }

    private static GameEconomy LoadShippedEconomy(Func<string, string> patchEconomy)
    {
        string dir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string economyJson = File.ReadAllText(Path.Combine(dir, GameEconomy.EconomyFile));
        patchEconomy(economyJson).Should().NotBe(economyJson, "the patch must apply to the shipped economy.json");
        return GameEconomy.Load(
            File.ReadAllText(Path.Combine(dir, GameEconomy.ItemsFile)),
            File.ReadAllText(Path.Combine(dir, GameEconomy.RecipesFile)),
            patchEconomy(economyJson),
            File.ReadAllText(Path.Combine(dir, GameEconomy.CraftingFeesFile)),
            File.ReadAllText(Path.Combine(dir, GameEconomy.LootFile)));
    }

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(5_000UL);

        public Harness()
        {
            GameEconomy economy = s_alwaysGold;
            WorldTables tables = TestTables.Of(economy.ItemRules, economy);
            GroundLootRig loot = new(this.Simulation, tables, _ids, this.Clock);
            this.GroundLoot = loot.Drops;
            this.Book = loot.Book;
            this.Identity = new LootSpawnIdentity(
                loot.Book, tables, this.Clock, characterId => this.OnlineNetworkIds.GetValueOrDefault(characterId), TickRate);
            this.Inventory = new InventoryService(
                this.Simulation,
                new BuildingGrid(TestStructures.Shipped),
                32f,
                TestGameplayEntropy.Create(1UL),
                tables,
                this.Clock,
                (_, _, _) => false,
                this.GroundLoot,
                state => this.DirtyMarks[state] = this.DirtyMarks.GetValueOrDefault(state) + 1,
                30);
            this.Pickup = new GroundLootPickupService(
                this.Simulation,
                loot.Book,
                loot.Walkover,
                this.Clock,
                static (_, _) => true,
                new BagPickup(tables, loot.Book, new BagReplicator(this.Outbound), new RecordingCharacterChanges(state => this.DirtyMarks[state] = this.DirtyMarks.GetValueOrDefault(state) + 1), static _ => false, static (_, _) => { }),
                new WalletPickup(loot.Book, new BagReplicator(this.Outbound), this.Clock, new RecordingCharacterChanges(state => this.DirtyMarks[state] = this.DirtyMarks.GetValueOrDefault(state) + 1), static (_, _, amount) => amount));
            this.Commerce = new EconomyService(TestGameplayEntropy.Create(42UL), TickRate, tables, this.Clock, this.GroundLoot, new BagReplicator(this.Outbound), new ChunkWorld2D(new ProceduralWorldGenerator(42UL), tileSize: 32f).NavGrid);
            this.Killer = this.CreatePlayer(1UL, 900UL, "Killer");
            this.Bystander = this.CreatePlayer(2UL, 901UL, "Bystander");
        }

        public WorldTickClock Clock { get; } = TestClock.At(KillTick);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public WorldSimulation Simulation { get; } = new();

        public OutboundTickBuffer Outbound { get; } = new();

        public GroundLootService GroundLoot { get; }

        public GroundLootBook Book { get; }

        public LootSpawnIdentity Identity { get; }

        public InventoryService Inventory { get; }

        public GroundLootPickupService Pickup { get; }

        public EconomyService Commerce { get; }

        public PlayerState Killer { get; }

        public PlayerState Bystander { get; }

        public Dictionary<PlayerState, int> DirtyMarks { get; } = [];

        /// <summary>Gets the current player network id of each online character.</summary>
        public Dictionary<Guid, ulong> OnlineNetworkIds { get; } = [];

        /// <summary>The killer logs out and back in: same character, new connection and new network id.</summary>
        public PlayerState ReconnectKiller()
        {
            _ = this.OnlineNetworkIds.Remove(this.Killer.Session.CharacterId);
            this.Simulation.DespawnEntity(this.Killer.Entity);
            return this.CreatePlayer(3UL, 950UL, "Killer", this.Killer.Session.CharacterId);
        }

        public bool Kill() => this.Commerce.TryRollLoot(this.Killer, "slime", 3, 77UL, Vector2.Zero);

        public IEnumerable<ulong> Ids() => this.LootIds().Where(id => this.Book.TryGet(id, out _));

        public IEnumerable<GroundDrop> Entries() =>
            this.Ids().Select(id => this.Book.TryGet(id, out GroundDrop e) ? e : default);

        public GroundDrop SingleGoldPile() => this.SingleGoldPileWithId().Entry;

        public (ulong Id, GroundDrop Entry) SingleGoldPileWithId()
        {
            List<(ulong Id, GroundDrop Entry)> piles =
            [
                .. this.Ids()
                    .Select(id => (id, this.Book.TryGet(id, out GroundDrop e) ? e : default))
                    .Where(x => x.Item2.Currency == CurrencyKind.Gold),
            ];
            piles.Should().ContainSingle("one kill drops one gold pile");
            return piles[0];
        }

        // Every id the harness gives goes to loot.
        private IEnumerable<ulong> LootIds()
        {
            for (ulong id = 5_001UL; id <= _ids.Last; id++)
            {
                yield return id;
            }
        }

        private PlayerState CreatePlayer(ulong connectionId, ulong networkId, string name, Guid characterId = default)
        {
            Guid id = characterId == Guid.Empty ? Guid.NewGuid() : characterId;
            ConnectedPlayerSession session = new(connectionId, Guid.NewGuid(), id, name, networkId, 0, 0);
            this.OnlineNetworkIds[id] = networkId;
            CharacterRecord character = new(session.CharacterId, session.AccountId, name, 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            return new PlayerState(session, this.Simulation.SpawnNetworkEntity(networkId, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        }
    }
}
