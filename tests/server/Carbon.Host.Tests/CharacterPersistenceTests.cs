// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Serialization;
using Carbon.Maps.Building;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Survival.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CharacterPersistenceTests
{
    [Fact]
    public void LoadInventory_UnreadableBlob_GrantsTheStarterLoadoutAndFlagsIt()
    {
        CharacterRecord fresh = Character() with { InventoryBlob = [], Flags = CharacterTraits.None };
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);

        CharacterRecord loaded = CharacterPersistenceService.LoadInventory(fresh, inventory);

        loaded.Flags.HasFlag(CharacterTraits.StarterLoadoutGranted).Should().BeTrue();
        inventory.Slots.ToArray().Should().Contain(s => !s.IsEmpty);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)3)]
    [InlineData((byte)4)]
    [InlineData((byte)5)]
    public void LoadInventory_RetiredFormatBlob_GrantsTheStarterLoadoutAndFlagsIt(byte retiredVersion)
    {
        // A row not in the current inventory format: header (version, capacity, count) and no entries.
        byte[] blob = [retiredVersion, 40, 0, 0, 0];
        CharacterRecord old = Character() with { InventoryBlob = blob, Flags = CharacterTraits.None };
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);

        CharacterRecord loaded = CharacterPersistenceService.LoadInventory(old, inventory);

        loaded.Flags.HasFlag(CharacterTraits.StarterLoadoutGranted).Should().BeTrue("the old row is reset, not crashed on");
        inventory.Slots.ToArray().Should().Contain(s => !s.IsEmpty);
    }

    [Fact]
    public void LoadInventory_UnreadableBlobOfAClasslessCharacter_LeavesTheBagEmpty()
    {
        CharacterRecord fresh = Character() with { InventoryBlob = [], Flags = CharacterTraits.None, Class = HeroArchetypeClass.None };
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);

        CharacterRecord loaded = CharacterPersistenceService.LoadInventory(fresh, inventory);

        loaded.Flags.HasFlag(CharacterTraits.StarterLoadoutGranted).Should().BeTrue();
        inventory.Slots.ToArray().Should().OnlyContain(s => s.IsEmpty, "a classless character has no starter kit to fall back to (ADR-030)");
    }

    [Fact]
    public void LoadInventory_SavedBlob_RestoresItUnchanged()
    {
        InventoryContainer saved = new(PlayerInventoryLayout.TotalCapacity);
        saved.SetSlot(3, new ItemSlot(4U, 7));
        CharacterRecord record = Character() with { InventoryBlob = InventoryBinaryCodec.Serialize(saved), Flags = CharacterTraits.None };
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);

        CharacterRecord loaded = CharacterPersistenceService.LoadInventory(record, inventory);

        loaded.Should().BeSameAs(record);
        inventory.GetSlot(3).Should().Be(new ItemSlot(4U, 7));
    }

    [Fact]
    public void ItemSlot_EnchantRoundTrip_CodecAndPersistence()
    {
        // ADR-052: the enchant lines and the enchant counter survive the inventory blob and the character load.
        _ = new ItemEnchantments(0UL, 0).TryAppend(new EnchantLine(1, 3), out ItemEnchantments one);
        _ = one.TryAppend(new EnchantLine(27, 5), out ItemEnchantments two);
        _ = two.RemoveAt(0).WithRank(0, 4).TryAppend(new EnchantLine(12, 2), out ItemEnchantments lines);
        lines.Count.Should().Be(2);
        lines.AppliedCount.Should().Be(3, "a cleanse keeps the counter");
        ItemSlot sword = new(3U, 1, InstanceId: 77UL, Durability: 180f, UpgradeLevel: 4, Enchantments: lines);
        InventoryContainer saved = new(PlayerInventoryLayout.TotalCapacity);
        saved.SetSlot(PlayerInventoryLayout.HeadSlot, sword);
        CharacterRecord record = Character() with { InventoryBlob = InventoryBinaryCodec.Serialize(saved), Flags = CharacterTraits.None };
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);

        _ = CharacterPersistenceService.LoadInventory(record, inventory);

        ItemSlot loaded = inventory.GetSlot(PlayerInventoryLayout.HeadSlot);
        loaded.Should().Be(sword);
        loaded.Enchantments[0].Should().Be(new EnchantLine(27, 4));
        loaded.Enchantments[1].Should().Be(new EnchantLine(12, 2));
        loaded.IsStackable.Should().BeFalse();
    }

    [Fact]
    public void ClampDurability_ItemsAboveTheirMax_AreCappedAndEverythingElseIsLeftAlone()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        float axeMax = rules.Items.GetRequired(StarterGameCatalog.WoodAxe).MaxDurability;
        float pickMax = rules.Items.GetRequired(StarterGameCatalog.StonePickaxe).MaxDurability;
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        inventory.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodAxe, 1, 0, axeMax + 40f));
        inventory.SetSlot(1, new ItemSlot(StarterGameCatalog.StonePickaxe, 1, 0, pickMax - 10f));
        inventory.SetSlot(2, ItemEnhancementPolicy.WithUpgradeLevel(new ItemSlot(StarterGameCatalog.WoodAxe, 1, 0, axeMax), 5) with { Durability = axeMax * 1.25f });
        inventory.SetSlot(3, new ItemSlot(StarterGameCatalog.WoodLog, 12));

        int clamped = CharacterPersistenceService.ClampDurability(rules, inventory);

        clamped.Should().Be(1);
        inventory.GetSlot(0).Durability.Should().Be(axeMax, "an axe saved under a higher max loads as full, not above 100 %");
        inventory.GetSlot(1).Durability.Should().Be(pickMax - 10f, "worn gear keeps its wear");
        inventory.GetSlot(2).Durability.Should().Be(axeMax * 1.25f, "a +5 axe may hold 125 % of the base max (enhancement.json)");
        inventory.GetSlot(3).Should().Be(new ItemSlot(StarterGameCatalog.WoodLog, 12));
    }

    [Fact]
    public void MarkDirtyThenFlush_SavesTheSnapshotAndKeepsItPendingUntilReleased()
    {
        Harness h = new();
        PlayerState player = h.Join(new Vector2(40f, 0f));
        player.Power = 7_000UL;

        h.Persistence.MarkDirty(player, inventoryChanged: true);
        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);

        CharacterRecord saved = batch.Should().ContainSingle().Subject;
        saved.Power.Should().Be(7_000UL);
        saved.PositionX.Should().Be(40f);
        player.IsPersistenceDirty.Should().BeFalse();
        player.IsInventoryDirty.Should().BeFalse();

        h.Players.Clear();
        h.Persistence.TryGetPending(h.Players.Values, saved.Id, out CharacterRecord? pending).Should().BeTrue("the save has not committed yet");
        pending.Should().BeSameAs(saved);

        h.Persistence.Release(batch);
        h.Persistence.TryGetPending(h.Players.Values, saved.Id, out _).Should().BeFalse();
    }

    [Fact]
    public void MarkDirty_PlayerInTheWorld_OnlyFlagsItAndTheFlushBuildsTheRecord()
    {
        // ALLOC-13: a mark no longer builds the record (about 560 B); the next flush builds it once, with the newest state.
        Harness h = new();
        PlayerState player = h.Join(new Vector2(40f, 0f));
        player.Power = 7_000UL;

        h.Persistence.MarkDirty(player, inventoryChanged: false);
        player.SourceCharacter.Power.Should().Be(1UL, "the mark only flags the player");
        player.IsPersistenceDirty.Should().BeTrue();

        player.Power = 8_000UL;
        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);
        batch.Should().ContainSingle().Which.Power.Should().Be(8_000UL, "the flush saves the state at flush time");
    }

    [Fact]
    public void SnapshotOnLeave_ThenTheEntityIsGone_TheFlushSavesTheStateAtLeave()
    {
        // The leave path snapshots before the world despawns the entity; the flush then has only that record.
        Harness h = new();
        PlayerState player = h.Join(new Vector2(40f, 0f));
        player.Power = 7_000UL;
        h.Simulation.Entities.SetTransform(player.Entity, new Transform2D(new Vector2(90f, 12f)));
        player.Inventory.SetSlot(0, new ItemSlot(1U, 3));

        h.Persistence.SnapshotOnLeave(player);
        h.Simulation.DespawnEntity(player.Entity);
        h.Players.Clear();
        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);

        CharacterRecord saved = batch.Should().ContainSingle().Subject;
        (saved.Power, saved.PositionX, saved.PositionY).Should().Be((7_000UL, 90f, 12f));
        InventoryContainer reloaded = new(4);
        InventoryBinaryCodec.TryDeserializeInto(saved.InventoryBlob, reloaded).Should().BeTrue();
        reloaded.GetSlot(0).Should().Be(new ItemSlot(1U, 3), "the inventory at leave was serialized");
    }

    [Fact]
    public void Requeue_FailedSave_IsSavedAgainByTheNextFlush()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Persistence.MarkDirty(player, inventoryChanged: false);
        List<CharacterRecord> failed = [];
        h.Persistence.CollectBatch(h.Players.Values, failed);
        h.Players.Clear();

        h.Persistence.Requeue(failed);
        List<CharacterRecord> retry = [];
        h.Persistence.CollectBatch(h.Players.Values, retry);

        retry.Should().ContainSingle().Which.Should().BeSameAs(failed[0]);
    }

    [Fact]
    public void CollectBatch_PlayerMovedFourPixelsSinceTheLastSave_IsSnapshotted()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Simulation.Entities.SetTransform(player.Entity, new Transform2D(new Vector2(3f, 0f)));
        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);
        batch.Should().BeEmpty("3px is below the save threshold");

        h.Simulation.Entities.SetTransform(player.Entity, new Transform2D(new Vector2(4f, 0f)));
        h.Persistence.CollectBatch(h.Players.Values, batch);

        batch.Should().ContainSingle().Which.PositionX.Should().Be(4f);
    }

    [Fact]
    public void TryGetPending_PlayerInTheWorld_BuildsTheLiveRecord()
    {
        Harness h = new();
        PlayerState player = h.Join(new Vector2(12f, 34f));

        h.Persistence.TryGetPending(h.Players.Values, player.SourceCharacter.Id, out CharacterRecord? live).Should().BeTrue();

        (live!.PositionX, live.PositionY).Should().Be((12f, 34f));
    }

    [Fact]
    public void Requeue_FailedSaveOfAnExchange_IsStillOwedAndGoesIntoTheNextBatch()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Persistence.MarkDirty(player, inventoryChanged: true);
        h.Persistence.MarkExchanged(player.SourceCharacter.Id);
        List<CharacterRecord> failed = [];
        h.Persistence.CollectBatch(h.Players.Values, failed);

        h.Persistence.Requeue(failed);

        h.Persistence.OwesExchange(player.SourceCharacter.Id).Should().BeTrue("the store does not hold the exchange");
        List<CharacterRecord> retry = [];
        h.Persistence.CollectBatch(h.Players.Values, retry);
        h.Persistence.OwesExchange(player.SourceCharacter.Id).Should().BeTrue("the retry has not committed");
        h.Persistence.Release(retry);
        h.Persistence.OwesExchange(player.SourceCharacter.Id).Should().BeFalse();
    }

    [Fact]
    public void Requeue_RecordDiscardedWhileBeingSaved_DoesNotReturn()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Persistence.MarkDirty(player, inventoryChanged: true);
        h.Persistence.MarkExchanged(player.SourceCharacter.Id);
        List<CharacterRecord> failed = [];
        h.Persistence.CollectBatch(h.Players.Values, failed);
        h.Players.Clear();

        h.Persistence.DiscardPending(player.SourceCharacter.Id);
        h.Persistence.Requeue(failed);

        h.Persistence.PendingCount.Should().Be(0, "a record handed on is no longer this world's to write");
        h.Persistence.OwesExchange(player.SourceCharacter.Id).Should().BeFalse();
        List<CharacterRecord> retry = [];
        h.Persistence.CollectBatch(h.Players.Values, retry);
        retry.Should().BeEmpty();
    }

    [Fact]
    public void Release_OfAnEqualCopy_KeepsTheRecordThatIsInFlight()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Persistence.MarkDirty(player, inventoryChanged: true);
        h.Persistence.MarkExchanged(player.SourceCharacter.Id);
        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);
        h.Players.Clear();

        h.Persistence.Release([batch[0] with { }]);

        h.Persistence.TryGetPending(h.Players.Values, batch[0].Id, out CharacterRecord? pending).Should().BeTrue();
        pending.Should().BeSameAs(batch[0]);
        h.Persistence.OwesExchange(batch[0].Id).Should().BeTrue();
    }

    [Fact]
    public void TryPatchPending_TheWaitingRecord_GetsALaterStampThanTheOneItReplaces()
    {
        Harness h = new();
        PlayerState player = h.Join(Vector2.Zero);
        h.Persistence.SnapshotOnLeave(player);
        h.Players.Clear();
        DateTimeOffset before = player.SourceCharacter.UpdatedAtUtc;

        h.Persistence.TryPatchPending(player.SourceCharacter.Id, record => record with { Gold = record.Gold + 5L }).Should().BeTrue();

        h.Persistence.TryGetPending(h.Players.Values, player.SourceCharacter.Id, out CharacterRecord? patched).Should().BeTrue();
        patched!.Gold.Should().Be(player.SourceCharacter.Gold + 5L);
        patched.UpdatedAtUtc.Should().BeAfter(before, "the clock stands still, and the copy read before must be known as older");
    }

    [Fact]
    public void CollectBatch_BothSidesOfATrade_GoIntoOneBatchAlsoAfterAFailedSave()
    {
        Harness h = new();
        PlayerState ann = h.Join(Vector2.Zero);
        PlayerState bo = h.Join(new Vector2(32f, 0f));
        foreach (PlayerState side in (PlayerState[])[ann, bo])
        {
            h.Persistence.MarkDirty(side, inventoryChanged: true);
            h.Persistence.MarkTraded(side.SourceCharacter.Id);
            h.Persistence.OwesSave(side.SourceCharacter.Id).Should().BeTrue();
        }

        List<CharacterRecord> batch = [];
        h.Persistence.CollectBatch(h.Players.Values, batch);
        batch.Select(r => r.Id).Should().BeEquivalentTo([ann.SourceCharacter.Id, bo.SourceCharacter.Id]);
        h.Persistence.OwesSave(ann.SourceCharacter.Id).Should().BeFalse("its partner is in the same batch");

        h.Persistence.Requeue(batch);
        h.Persistence.OwesSave(ann.SourceCharacter.Id).Should().BeTrue("a failed save waits to be retried");
        List<CharacterRecord> retry = [];
        h.Persistence.CollectBatch(h.Players.Values, retry);

        retry.Should().BeEquivalentTo(batch);
    }

    private static CharacterRecord Character() => new(
        Guid.NewGuid(), Guid.NewGuid(), "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(600UL);

        public Harness()
        {
            ItemRules rules = ItemRules.LoadShippedDefaults();
            NeedsService needs = new(this.Simulation, new BuildingGrid(TestStructures.Shipped), 32f, TestTables.Of(rules), new NeedsConfig(), null, TestGameplayEntropy.Create(1UL));
            StatusEffectService? statusEffects = null;
            StatusSaveCodec savedStatuses = new(() => statusEffects!.Catalog, 30);
            statusEffects = new StatusEffectService(this.Simulation, 30, null, savedStatuses);
            this.Persistence = new CharacterPersistenceService(this.Simulation, needs, statusEffects, savedStatuses, new ManualClock());
        }

        public WorldSimulation Simulation { get; } = new();

        public Dictionary<ulong, PlayerState> Players { get; } = new();

        public CharacterPersistenceService Persistence { get; }

        public PlayerState Join(Vector2 position)
        {
            ulong netId = _ids.Next();
            CharacterRecord character = Character() with { PositionX = position.X, PositionY = position.Y };
            ConnectedPlayerSession session = new(netId, character.AccountId, character.Id, character.Name, netId, 0, 0);
            PlayerState state = new(session, this.Simulation.SpawnNetworkEntity(netId, position, 7f), character, new InventoryContainer(4))
            {
                LastSavedPosition = position,
            };
            this.Players[netId] = state;
            return state;
        }
    }
}
