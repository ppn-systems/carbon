// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Procedural loot rolled into materialized Overworld village and shrine chests (ADR-072): role-specific themed pools,
/// random slot scatter like Minecraft, optional forge upgrades / enchants on Smithy and Shrine gear, and idempotency
/// across server restarts so looted chests stay looted.
/// </summary>
public sealed class VillageChestLootTests
{
    private const ulong PlayerConn = 811UL;

    [Fact]
    public void Roll_EveryVillageChestRole_ProducesValidScatteredLoot()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        GameplayEntropy entropy = TestGameplayEntropy.Create(1337UL);
        GameplayKey key = entropy.KeyAt(1UL);

        VillageBuildingRole[] roles =
        [
            VillageBuildingRole.House,
            VillageBuildingRole.Smithy,
            VillageBuildingRole.Store,
            VillageBuildingRole.OreExchange,
            VillageBuildingRole.FoodMarket,
            VillageBuildingRole.Shrine,
        ];

        foreach (VillageBuildingRole role in roles)
        {
            HashSet<int> occupiedSlotsSeen = [];
            for (int i = 0; i < 16; i++)
            {
                ChestState chest = VillageChestLootRoller.Roll(role, tileX: i * 13, tileY: -i * 7, rules, in key);
                chest.IsEmpty.Should().BeFalse($"{role} chest {i} must contain rolled loot");
                chest.OccupiedCount.Should().BeInRange(2, 6);

                ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
                for (int s = 0; s < slots.Length; s++)
                {
                    if (slots[s].IsEmpty)
                    {
                        continue;
                    }

                    _ = occupiedSlotsSeen.Add(s);
                    rules.ItemCatalog.TryGet(slots[s].ItemId, out ItemCatalogEntry? def).Should().BeTrue($"rolled item {slots[s].ItemId} in {role} exists");
                    slots[s].Quantity.Should().BeInRange(1, def!.MaxStack);
                    slots[s].FreshnessSeconds.Should().Be(0f, "unopened chest food does not spoil before pickup");
                    if (def.MaxDurability > 0f)
                    {
                        slots[s].Quantity.Should().Be(1);
                        slots[s].InstanceId.Should().NotBe(0UL);
                        slots[s].Durability.Should().BeGreaterThan(0f);
                    }
                }
            }

            occupiedSlotsSeen.Count.Should().BeGreaterThan(10, $"{role} chest stacks scatter randomly across slots");
        }
    }

    [Fact]
    public void Roll_SmithyAndShrine_CanRollUpgradedAndEnchantedGear()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        GameplayEntropy entropy = TestGameplayEntropy.Create(2026UL);
        GameplayKey key = entropy.KeyAt(10UL);

        bool smithyUpgraded = false;
        bool shrineEnchanted = false;
        bool shrineUpgraded = false;

        for (int i = 0; i < 160 && !(smithyUpgraded && shrineEnchanted && shrineUpgraded); i++)
        {
            ChestState smithy = VillageChestLootRoller.Roll(VillageBuildingRole.Smithy, i, i * 3, rules, in key);
            foreach (StoredItemSlot slot in smithy.Slots)
            {
                if (!slot.IsEmpty && slot.UpgradeLevel > 0)
                {
                    smithyUpgraded = true;
                }
            }

            ChestState shrine = VillageChestLootRoller.Roll(VillageBuildingRole.Shrine, i * 5, -i, rules, in key);
            foreach (StoredItemSlot slot in shrine.Slots)
            {
                if (!slot.IsEmpty && slot.UpgradeLevel > 0)
                {
                    shrineUpgraded = true;
                }

                if (!slot.IsEmpty && slot.EnchantCount > 0)
                {
                    shrineEnchanted = true;
                }
            }
        }

        smithyUpgraded.Should().BeTrue("smithy gear rolls occasional forge levels");
        shrineUpgraded.Should().BeTrue("shrine gear rolls forge levels");
        shrineEnchanted.Should().BeTrue("shrine gear rolls enchantments");
    }

    [Fact]
    public void Roll_UsesEntropyDeterministically_AndVariesAcrossTilesAndKeys()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        GameplayKey keyA = TestGameplayEntropy.Create(111UL).KeyAt(1UL);
        GameplayKey keyB = TestGameplayEntropy.Create(222UL).KeyAt(1UL);

        ChestState first = VillageChestLootRoller.Roll(VillageBuildingRole.House, 10, 20, rules, in keyA);
        ChestState same = VillageChestLootRoller.Roll(VillageBuildingRole.House, 10, 20, rules, in keyA);
        ChestState movedTile = VillageChestLootRoller.Roll(VillageBuildingRole.House, 11, 20, rules, in keyA);
        ChestState otherKey = VillageChestLootRoller.Roll(VillageBuildingRole.House, 10, 20, rules, in keyB);

        first.Slots.ToArray().Should().Equal(same.Slots.ToArray());
        first.Slots.ToArray().Should().NotEqual(movedTile.Slots.ToArray());
        first.Slots.ToArray().Should().NotEqual(otherKey.Slots.ToArray());
    }

    [Fact]
    public void TryRollForSite_RespectsVillageCap_AndLeavesSomeVillagesEmpty()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        GameplayKey key = TestGameplayEntropy.Create(1337UL).KeyAt(1UL);

        int emptyVillages = 0;
        int stockedVillages = 0;
        for (int site = 0; site < 100; site++)
        {
            int seeded = 0;
            VillageBuildingRole[] siteChests =
            [
                VillageBuildingRole.Smithy,
                VillageBuildingRole.Store,
                VillageBuildingRole.OreExchange,
                VillageBuildingRole.FoodMarket,
                VillageBuildingRole.House,
                VillageBuildingRole.House,
                VillageBuildingRole.House,
            ];
            for (int c = 0; c < siteChests.Length; c++)
            {
                if (VillageChestLootRoller.TryRollForSite(siteChests[c], (site * 10) + c, site, site, site * 3, seeded, rules, in key, out ChestState rolled))
                {
                    rolled.IsEmpty.Should().BeFalse();
                    seeded++;
                }
            }

            seeded.Should().BeLessThanOrEqualTo(VillageChestLootRoller.MaxStockedChestsPerVillage);
            if (seeded == 0)
            {
                emptyVillages++;
            }
            else
            {
                stockedVillages++;
            }
        }

        emptyVillages.Should().BeGreaterThan(5, "some villages have no treasure chests at all");
        stockedVillages.Should().BeGreaterThan(20, "most villages still spawn 2..4 looted chests");

        VillageChestLootRoller.TryRollForSite(VillageBuildingRole.Shrine, 10, 20, 0, 0, VillageChestLootRoller.MaxStockedChestsPerVillage + 5, rules, in key, out ChestState shrineChest)
            .Should().BeTrue("shrines always carry loot even beyond village caps");
        shrineChest.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task AuthoritativeWorld_VillageMaterialization_SeedsChestsOnceAndDoesNotRefillAfterRestart()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-village-chest-loot-{Guid.NewGuid():N}.db");
        try
        {
            (int X, int Y) emptiedChest = default;
            Dictionary<(int X, int Y), StoredItemSlot[]> baselineSnapshots = [];

            using (Fixture first = await Fixture.CreateAsync(dbPath).ConfigureAwait(true))
            {
                List<List<(int X, int Y)>> candidateVillages = first.FindVillageChestSites();
                candidateVillages.Should().NotBeEmpty();

                foreach (List<(int X, int Y)> siteChests in candidateVillages)
                {
                    await first.EnterAtAsync(siteChests[0].X, siteChests[0].Y).ConfigureAwait(true);

                    Dictionary<(int X, int Y), StoredItemSlot[]> snapshots = [];
                    foreach ((int tx, int ty) in siteChests)
                    {
                        if (first.TryReadChest(tx, ty, out ChestState? state) && state is not null && !state.IsEmpty)
                        {
                            snapshots[(tx, ty)] = state.Slots.ToArray();
                        }
                    }

                    snapshots.Count.Should().BeLessThanOrEqualTo(VillageChestLootRoller.MaxStockedChestsPerVillage);
                    if (snapshots.Count > 0)
                    {
                        baselineSnapshots = snapshots;
                        foreach ((int X, int Y) key in snapshots.Keys)
                        {
                            emptiedChest = key;
                            break;
                        }

                        break;
                    }
                }

                baselineSnapshots.Should().NotBeEmpty("at least one nearby village site rolls stocked chests");
                await first.EnterAtAsync(emptiedChest.X, emptiedChest.Y).ConfigureAwait(true);

                // Empty the chosen chest via queued ChestTransferAsync calls.
                ChestState toEmpty = first.ReadChest(emptiedChest.X, emptiedChest.Y)!;
                StoredItemSlot[] initialSlots = toEmpty.Slots.ToArray();
                for (byte s = 0; s < ChestState.SlotCount; s++)
                {
                    if (!initialSlots[s].IsEmpty)
                    {
                        OpStatus takeStatus = await first.TakeAsync(emptiedChest.X, emptiedChest.Y, s, initialSlots[s].ItemId).ConfigureAwait(true);
                        takeStatus.Should().Be(OpStatus.Ok);
                    }
                }

                ChestState? afterEmptying = first.ReadChest(emptiedChest.X, emptiedChest.Y);
                (afterEmptying is null || afterEmptying.IsEmpty).Should().BeTrue();
                await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            }

            // Boot a fresh world backed by the same SQLite DB and re-enter at the village:
            // emptied chest stays empty; untouched chests preserve their original rolled loot.
            using Fixture second = await Fixture.CreateAsync(dbPath).ConfigureAwait(true);
            await second.EnterAtAsync(emptiedChest.X, emptiedChest.Y).ConfigureAwait(true);

            ChestState? reloadedEmptied = second.ReadChest(emptiedChest.X, emptiedChest.Y);
            (reloadedEmptied is null || reloadedEmptied.IsEmpty).Should().BeTrue("emptied village chest must not refill on restart");

            foreach (KeyValuePair<(int X, int Y), StoredItemSlot[]> kvp in baselineSnapshots)
            {
                if (kvp.Key == emptiedChest)
                {
                    continue;
                }

                second.TryReadChest(kvp.Key.X, kvp.Key.Y, out ChestState? reloadedOther).Should().BeTrue();
                reloadedOther!.Slots.ToArray().Should().Equal(kvp.Value, "untouched chests keep exact persisted loot");
            }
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

    private sealed class Fixture : IDisposable
    {
        private readonly Guid _accountId = Guid.NewGuid();
        private readonly SqliteAccountStore _accounts;

        private Fixture(SqliteConnectionFactory factory, GameEconomy economy)
        {
            this.Factory = factory;
            this.Characters = new SqliteCharacterStore(factory);
            _accounts = new SqliteAccountStore(factory);
            this.World = new AuthoritativeWorld(
                1337UL,
                32f,
                0.0008f,
                30,
                new SqliteChunkDeltaStore(factory),
                this.Characters,
                new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
                economy: economy,
                entropy: TestGameplayEntropy.Create(1337UL));
        }

        public SqliteConnectionFactory Factory { get; }

        public SqliteCharacterStore Characters { get; }

        public AuthoritativeWorld World { get; }

        public static async Task<Fixture> CreateAsync(string dbPath)
        {
            SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(factory, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            return fixture;
        }

        public List<List<(int X, int Y)>> FindVillageChestSites()
        {
            PointOfInterestResolver? landmarks = this.World.Chunks.Generator.Landmarks;
            landmarks.Should().NotBeNull();
            List<List<(int X, int Y)>> sites = [];
            for (int sy = -8; sy <= 8; sy++)
            {
                for (int sx = -8; sx <= 8; sx++)
                {
                    PointOfInterest poi = landmarks.GetSite(sx, sy);
                    if (poi.Type != PointOfInterestKind.RiverVillage)
                    {
                        continue;
                    }

                    LandmarkLayout layout = landmarks.GetLayout(sx, sy);
                    List<(int X, int Y)> tiles = [];
                    foreach (VillagePlot plot in layout.Plots)
                    {
                        foreach (VillageFurniture furniture in plot.Template.Furniture)
                        {
                            if (furniture.Type == StructureKind.WoodChest)
                            {
                                tiles.Add(plot.ToWorld(furniture.X, furniture.Y));
                            }
                        }
                    }

                    if (tiles.Count >= 1)
                    {
                        sites.Add(tiles);
                    }
                }
            }

            return sites;
        }

        public async Task EnterAtAsync(int tileX, int tileY)
        {
            if (await _accounts.FindByIdAsync(_accountId).ConfigureAwait(true) is null)
            {
                string user = $"looter_{_accountId:N}";
                (await _accounts.TryCreateAsync(new AccountRecord(_accountId, user, user.ToUpperInvariant(), Bytes32.Zero, [4, 5, 6], DateTimeOffset.UtcNow, false)).ConfigureAwait(true))
                    .Should().BeTrue();
            }

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            CharacterRecord record = new(
                Guid.NewGuid(),
                _accountId,
                $"L{Guid.NewGuid():N}"[..16],
                1,
                default,
                (tileX + 0.5f) * 32f,
                (tileY + 0.5f) * 32f,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                DateTimeOffset.UtcNow);
            (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            _ = this.World.LeaveWorld(PlayerConn);
            this.World.TryEnterWorld(PlayerConn, record).Status.Should().Be(OpStatus.Ok);
            for (int i = 0; i < 4; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public bool TryReadChest(int tileX, int tileY, out ChestState? chest)
        {
            chest = null;
            if (!this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) ||
                delta is null)
            {
                return false;
            }

            return delta.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out chest);
        }

        public ChestState? ReadChest(int tileX, int tileY) => this.TryReadChest(tileX, tileY, out ChestState? c) ? c : null;

        public Task<OpStatus> TakeAsync(int tileX, int tileY, byte chestSlot, ushort expectedItemId) =>
            this.RunAsync(this.World.Storage.SubmitChestTransferAsync(
                PlayerConn,
                tileX,
                tileY,
                chestSlot,
                take: true,
                bagSlot: ushort.MaxValue,
                quantity: 0,
                expectedItemId: expectedItemId));

        private async Task<OpStatus> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Dispose()
        {
            this.Factory.Dispose();
            SqliteConnection.ClearAllPools();
        }
    }
}
