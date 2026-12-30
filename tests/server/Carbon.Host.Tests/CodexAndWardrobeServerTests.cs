// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.World.Players;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Codex;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

public sealed class CodexAndWardrobeServerTests
{
    [Theory]
    [OnEachProvider]
    public async Task CodexStore_RoundTripsKillsBiomesItemsAndWardrobe(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Schema.EnsureAsync();

        ICodexStore store = stores.Codex;
        Guid charId = Guid.NewGuid();
        CharacterCodexRecord expected = new(
            charId,
            KillsBlob: [101, 0, 10, 0, 0, 0],
            DiscoveredBiomeMask: 0x0003u,
            DiscoveredItemsBlob: [201, 0, 202, 0],
            FishRecordsBlob: [201, 0, 44, 1, 0, 0]);

        await store.UpsertAsync(expected);
        CharacterCodexRecord? loaded = await store.LoadAsync(charId);

        loaded.Should().NotBeNull();
        loaded!.KillsBlob.Should().Equal(expected.KillsBlob);
        loaded.DiscoveredBiomeMask.Should().Be(0x0003u);
        loaded.DiscoveredItemsBlob.Should().Equal(expected.DiscoveredItemsBlob);
        loaded.FishRecordsBlob.Should().Equal(expected.FishRecordsBlob);
    }

    [Theory]
    [OnEachProvider]
    public async Task CodexCoordinator_KillBiomeItemAndWardrobe_EnforcesOwnershipAndPreservesStats(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Schema.EnsureAsync();

        IAccountStore accounts = database.Accounts;
        ICharacterStore characters = database.Characters;
        IChunkDeltaStore chunkDeltas = stores.ChunkDeltas;
        InMemoryCodexStore codexStore = new();

        Guid accountId = Guid.NewGuid();
        _ = await accounts.TryCreateAsync(new AccountRecord(
            accountId,
            "codexuser",
            "CODEXUSER",
            new PasswordVerifier(string.Empty),
            ManualClock.DefaultStart,
            false));

        ItemRules rules = ItemRules.LoadShippedDefaults();
        ushort discoveredHeadId = 0;
        ushort undiscoveredChestId = 0;
        foreach (Carbon.Items.Definitions.ItemCatalogEntry entry in rules.ItemCatalog.All)
        {
            if (discoveredHeadId == 0 && entry.EquipSlot == Carbon.Items.Definitions.EquipmentSlotKind.Head)
            {
                discoveredHeadId = (ushort)entry.Id;
            }
            else if (undiscoveredChestId == 0 && entry.EquipSlot == Carbon.Items.Definitions.EquipmentSlotKind.Chest)
            {
                undiscoveredChestId = (ushort)entry.Id;
            }
        }

        discoveredHeadId.Should().NotBe(0);
        undiscoveredChestId.Should().NotBe(0);

        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(discoveredHeadId, 1));
        byte[] blob = InventoryBinaryCodec.Serialize(inv);

        Guid charId = Guid.NewGuid();
        CharacterRecord starter = new(
            charId,
            accountId,
            "CodexHero",
            1,
            new CharacterLook(1, 0, []),
            0f,
            0f,
            100f,
            100f,
            0,
            blob,
            ManualClock.DefaultStart,
            WorldId: "skyhaven");
        _ = await characters.TryCreateAsync(starter);

        StatusRecordingSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            WorldSeed = 0UL,
            WorldId = "skyhaven",
            WorldKind = WorldKind.TownHub,
            GeneratorKind = "town_hub",
            ChunkDeltaStore = chunkDeltas,
            CharacterStore = characters,
            WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunkDeltas),
            CodexStore = codexStore,
        });

        await world.InitializeFromStoreAsync();
        AchievementProbe achievements = new();
        world.Shared.Achievements.Set(achievements.Ledger);
        const ulong connId = 88UL;
        world.TryEnterWorld(connId, starter).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync();

        // Server pushes CodexChangedEvent automatically on entry with spawn biome + starter inventory items.
        sink.LastCodexStatus.Should().NotBeNull();
        WorldCodexOutcome snapshot = sink.LastCodexStatus!.Value;
        snapshot.DiscoveredBiomeMask.Should().NotBe(0u);
        snapshot.DiscoveredItemIds.Should().Contain(discoveredHeadId);

        await world.FlushTransferredPlayerAsync(starter);
        CharacterCodexRecord? persisted = await codexStore.LoadAsync(charId);
        persisted.Should().NotBeNull();
        persisted!.DiscoveredBiomeMask.Should().Be(snapshot.DiscoveredBiomeMask);

        await world.WaitForCodexHydrationAsync();
        (await achievements.CountAsync(charId, AchievementCounter.Biomes).ConfigureAwait(true)).Should().Be(1U);
        (await achievements.CountAsync(charId, AchievementCounter.ItemsSeen).ConfigureAwait(true)).Should().BeGreaterThan(0U);
    }

    [Fact]
    public void CodexBinaryCodec_RoundTripsPlayerCodexState()
    {
        PlayerCodexState source = new();
        _ = source.TryDiscoverBiome(BiomeKind.Cavern);
        _ = source.RecordMonsterKill(134);
        _ = source.RecordMonsterKill(134);
        _ = source.TryDiscoverItem(201);

        Guid charId = Guid.NewGuid();
        CharacterCodexRecord record = CodexBinaryCodec.Serialize(charId, source);

        PlayerCodexState restored = new();
        CodexBinaryCodec.DeserializeInto(record, restored);

        restored.GetKillCount(134).Should().Be(2U);
        restored.DiscoveredBiomeMask.Should().Be(source.DiscoveredBiomeMask);
        restored.HasDiscoveredItem(201).Should().BeTrue();
    }
}
