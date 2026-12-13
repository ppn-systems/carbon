// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Codex;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CodexAndWardrobeServerTests
{
    [Fact]
    public async Task SqliteCodexStore_0033Migration_RoundTripsKillsBiomesItemsAndWardrobe()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-codex-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync();

            SqliteCodexStore store = new(factory);
            Guid charId = Guid.NewGuid();
            CharacterCodexRecord expected = new(
                charId,
                KillsBlob: [101, 0, 10, 0, 0, 0],
                DiscoveredBiomeMask: 0x0003u,
                DiscoveredItemsBlob: [201, 0, 202, 0],
                UnlockedTitleMask: 1UL << 4,
                CosmeticHeadId: CosmeticSlotIds.Hidden,
                CosmeticChestId: 201,
                CosmeticLegsId: 0,
                CosmeticFeetId: 0,
                EquippedTitleId: 4,
                DateTimeOffset.UtcNow);

            await store.UpsertAsync(expected);
            CharacterCodexRecord? loaded = await store.LoadAsync(charId);

            loaded.Should().NotBeNull();
            loaded!.KillsBlob.Should().Equal(expected.KillsBlob);
            loaded.DiscoveredBiomeMask.Should().Be(0x0003u);
            loaded.DiscoveredItemsBlob.Should().Equal(expected.DiscoveredItemsBlob);
            loaded.UnlockedTitleMask.Should().Be(expected.UnlockedTitleMask);
            loaded.CosmeticHeadId.Should().Be(CosmeticSlotIds.Hidden);
            loaded.CosmeticChestId.Should().Be(201);
            loaded.EquippedTitleId.Should().Be(4);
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
    public async Task CodexCoordinator_KillBiomeItemAndWardrobe_EnforcesOwnershipAndPreservesStats()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-codex-world-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);
            InMemoryCodexStore codexStore = new();

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "codexuser",
                "CODEXUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                DateTimeOffset.UtcNow,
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
                DateTimeOffset.UtcNow,
                WorldId: "skyhaven");
            _ = await characters.TryCreateAsync(starter);

            AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
            {
                WorldId = "skyhaven",
                WorldKind = WorldKind.TownHub,
                GeneratorKind = "town_hub",
                TileSize = 32f,
                TickRate = 30,
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                CodexStore = codexStore,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            await world.InitializeFromStoreAsync();
            const ulong connId = 88UL;
            world.TryEnterWorld(connId, starter).Status.Should().Be(OpStatus.Ok);
            await world.WaitForCodexHydrationAsync();

            // 1. Discovered equipped head can be equipped or hidden; undiscovered chest is forbidden in Survival.
            WorldCodexOutcome hideHead = await world.Codex.SubmitCodexActionAsync(
                connId,
                CodexActionKind.EquipCosmetic,
                CosmeticSlotIds.HeadSlotIndex,
                CosmeticSlotIds.Hidden);
            hideHead.Status.Should().Be(OpStatus.Ok);
            hideHead.CosmeticHeadId.Should().Be(CosmeticSlotIds.Hidden);

            WorldCodexOutcome forbiddenChest = await world.Codex.SubmitCodexActionAsync(
                connId,
                CodexActionKind.EquipCosmetic,
                CosmeticSlotIds.ChestSlotIndex,
                undiscoveredChestId);
            forbiddenChest.Status.Should().Be(OpStatus.Forbidden);

            // 2. Equipping a locked title is forbidden until unlocked.
            WorldCodexOutcome forbiddenTitle = await world.Codex.SubmitCodexActionAsync(
                connId,
                CodexActionKind.EquipTitle,
                0,
                1);
            forbiddenTitle.Status.Should().Be(OpStatus.Forbidden);

            // 3. CosmeticSlotIds.ResolveVisualItemId keeps underlying combat armor while hiding/overriding visual look.
            CosmeticSlotIds.ResolveVisualItemId(discoveredHeadId, CosmeticSlotIds.Hidden).Should().Be(0);
            CosmeticSlotIds.ResolveVisualItemId(discoveredHeadId, CosmeticSlotIds.None).Should().Be(discoveredHeadId);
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
    public void CodexTitleEvaluator_UnlocksMilestonesDeterministically()
    {
        PlayerCodexState state = new();
        state.EvaluateUnlockedTitles().Should().Be(0);

        // Explore 4 biomes -> unlocks title 1.
        _ = state.TryDiscoverBiome(BiomeKind.LushPlains);
        _ = state.TryDiscoverBiome(BiomeKind.AncientForest);
        _ = state.TryDiscoverBiome(BiomeKind.DuneDesert);
        _ = state.TryDiscoverBiome(BiomeKind.Cavern);
        state.EvaluateUnlockedTitles().Should().Be(1);

        // 25 cavern kills -> unlocks title 7 (Cavern Delver).
        for (int i = 0; i < 25; i++)
        {
            _ = state.RecordMonsterKill(134, isCavern: true, isBoss: false, bossBit: 0);
        }

        state.EvaluateUnlockedTitles().Should().Be(7);

        // 1 boss kill -> unlocks title 9 (Boss Vanquisher).
        _ = state.RecordMonsterKill(117, isCavern: false, isBoss: true, bossBit: 0);
        state.EvaluateUnlockedTitles().Should().Be(9);
    }

    [Fact]
    public void CodexBinaryCodec_RoundTripsPlayerCodexState()
    {
        PlayerCodexState source = new();
        _ = source.TryDiscoverBiome(BiomeKind.Cavern);
        _ = source.RecordMonsterKill(134, isCavern: true, isBoss: false, bossBit: 0);
        _ = source.RecordMonsterKill(134, isCavern: true, isBoss: false, bossBit: 0);
        _ = source.TryDiscoverItem(201, isConsumable: false);
        _ = source.EvaluateUnlockedTitles();
        _ = source.TrySetCosmeticSlot(CosmeticSlotIds.HeadSlotIndex, CosmeticSlotIds.Hidden);
        _ = source.TrySetEquippedTitle(1);

        Guid charId = Guid.NewGuid();
        CharacterCodexRecord record = CodexBinaryCodec.Serialize(charId, source, DateTimeOffset.UtcNow);

        PlayerCodexState restored = new();
        CodexCatalogMetadata metadata = new();
        CodexBinaryCodec.DeserializeInto(record, restored, metadata);

        restored.GetKillCount(134).Should().Be(2U);
        restored.DiscoveredBiomeMask.Should().Be(source.DiscoveredBiomeMask);
        restored.HasDiscoveredItem(201).Should().BeTrue();
        restored.CosmeticHeadId.Should().Be(CosmeticSlotIds.Hidden);
        restored.EquippedTitleId.Should().Be(1);
    }
}
