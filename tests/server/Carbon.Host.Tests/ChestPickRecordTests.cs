// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Economy;
using Carbon.Economy.Chests;
using Carbon.Economy.Treasure;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the chest rollers put into village and cavern chests from fixed seeds.</summary>
public sealed class ChestPickRecordTests
{
    [Fact]
    public void VillageChest_FixedSeeds_PicksAsRecorded()
    {
        ItemRules shipped = ItemRules.LoadShippedDefaults();
        ItemRules rules = new(
            shipped.ItemCatalog,
            shipped.RecipeCatalog,
            shipped.Enhancement,
            shipped.Repair,
            EnchantmentCompiler.LoadFromJson(TestEnchantments.Json, shipped.ItemCatalog),
            shipped.LuckyWheel,
            shipped.ItemSets,
            shipped.Gems);
        VillageBuildingRole[] roles =
        [
            VillageBuildingRole.House, VillageBuildingRole.Smithy, VillageBuildingRole.Store,
            VillageBuildingRole.OreExchange, VillageBuildingRole.FoodMarket, VillageBuildingRole.Shrine,
        ];

        VillageChestTable table = VillageChestTable.LoadFromJson(
            File.ReadAllText(RepositoryPaths.ConfigFile(VillageChestTable.FileName)), rules.ItemCatalog);

        string digest = PickRecord.Of(seed =>
        {
            GameplayKey key = TestGameplayKeys.Key(seed);
            ChestState chest = VillageChestLootRoller.Roll(table, roles[(int)(seed % 6)], (int)seed * 13, (int)seed * -7, rules, in key);
            StringBuilder text = new();
            for (int i = 0; i < ChestState.SlotCount; i++)
            {
                Append(text, chest.GetSlot(i));
            }

            return text.ToString();
        });

        digest.Should().Be("DCE06A4424D9D3BDB64C9947B3FD351327E72F9F70E9CCAEE4BFC3F86F71E416");
    }

    [Fact]
    public void CavernChest_FixedSeeds_PicksAsRecorded()
    {
        ChestLootPool pool = TreasureTable.LoadFromJson(
            File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "treasure.json")),
            ItemRules.LoadShippedDefaults().ItemCatalog).MineLoot.All[0].Crypt;
        IGameplayEntropy entropy = TestGameplayKeys.Entropy(203UL);

        string digest = PickRecord.Of(seed =>
        {
            Span<StoredItemSlot> slots = stackalloc StoredItemSlot[8];
            int count = CavernChestLootRoller.Roll(
                entropy,
                pool,
                GameplayDomain.ChestLoot,
                (4, 6),
                new ChestFill(TileX: (int)seed, TileY: (int)seed * 3, Tick: seed, FilledAtUnixMs: (long)seed * 1000L),
                slots);
            StringBuilder text = new();
            for (int i = 0; i < count; i++)
            {
                Append(text, slots[i]);
            }

            return text.ToString();
        });

        digest.Should().Be("32735F410CD9C4CF9788E2FD0F387BE6D8D236BC085632C7FD9C3F2BBBC79075");
    }

    // Durability is left out: it is the item's own number, not a pick.
    private static void Append(StringBuilder text, in StoredItemSlot slot) =>
        text.Append(slot.ItemId).Append('x').Append(slot.Quantity).Append('#').Append(slot.InstanceId).Append('+')
            .Append(slot.UpgradeLevel).Append('e').Append(slot.EnchantCount).Append(':').Append(slot.EnchantLines).Append(';');
}
