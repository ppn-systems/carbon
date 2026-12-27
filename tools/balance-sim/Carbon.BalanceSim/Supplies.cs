// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Economy;
using Carbon.Economy.Config.Modeling;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>The scrolls, potions and masonry a player keeps making and buying beside its gear.</summary>
internal sealed class Supplies(GameEconomy economy, GearLadder ladder, CharacterState state, Purse purse, Workshop workshop, Wardrobe wardrobe)
{
    private const long CoalSmeltReserveFloor = 200L;

    // Surplus stockpile refinement sinks (masonry and ore smelting) crafted directly from ingredients above the floor.
    private static readonly (string Code, int BatchPerHour, bool UsesCoal)[] s_stockRefinementCrafts =
    [
        ("stone_brick", 30, false),
        ("copper_ingot", 16, true),
        ("iron_ingot", 24, true),
        ("gold_ingot", 16, true),
    ];

    // Surplus stockpile sinks a survival/dungeon player crafts periodically once materials exceed Workshop.SurplusCraftFloor.
    private static readonly (string Code, int BatchPerHour, bool AllowVendorHerbs)[] s_stockConsumableCrafts =
    [
        ("hand_torch", 12, false),
        ("greater_health_potion", 32, false),
        ("soul_lantern", 16, false),
        ("ember_tonic", 32, false),
        ("dungeon_ward_elixir", 20, false),
        ("small_health_potion", 10, true),
        ("slime_jelly_preserve", 6, true),
        ("mana_tonic", 8, true),
        ("resin_salve", 6, true),
        ("silk_bandage", 8, false),
        ("venom_draught", 6, false),
        ("home_recall_scroll", 6, false),
    ];

    // Surplus alchemy transmutations into enchanting and forge scrolls that stay in the stockpile for Forge()/Enchant().
    private static readonly (string Code, int BatchPerHour, long MaxHeld)[] s_stockScrollCrafts =
    [
        ("enchant_scroll_minor", 4, 16),
        ("enchant_scroll_greater", 12, 40),
        ("enchant_scroll_ancient", 8, 24),
        ("blessed_forge_scroll", 10, 32),
    ];

    private double _consumableCarry;

    /// <summary>Once an hour stocks scrolls and supplies from surplus materials, then buys the stage's consumables.</summary>
    /// <param name="level">Current level.</param>
    /// <param name="hours">Hours since the last call.</param>
    public void Stock(int level, double hours)
    {
        _consumableCarry += hours;
        if (_consumableCarry < 1d)
        {
            return;
        }

        _consumableCarry -= 1d;
        long floor = wardrobe.LowestBest >= ladder.TierCount ? 10L : Workshop.SurplusCraftFloor;

        // Transmute surplus forge_ward_scroll drops into blessed_forge_scroll with a low floor on the scroll itself.
        if (economy.Items.TryGetByCode("blessed_forge_scroll", out ItemCatalogEntry? blessedScroll))
        {
            for (int n = 0; n < 12 && state.Stock.Count(blessedScroll.Id) < 32; n++)
            {
                if (!workshop.TryCraftForStock(blessedScroll.Id, resourceFloor: 5L))
                {
                    break;
                }
            }
        }

        // First craft alchemy scrolls from surplus monster drops so Forge() and Enchant() consume them before vendor gold.
        foreach ((string code, int maxPerHour, long maxHeld) in s_stockScrollCrafts)
        {
            if (!economy.Items.TryGetByCode(code, out ItemCatalogEntry? scroll))
            {
                continue;
            }

            for (int n = 0; n < maxPerHour && state.Stock.Count(scroll.Id) < maxHeld; n++)
            {
                if (!workshop.TryCraftForStock(scroll.Id, floor))
                {
                    break;
                }
            }
        }

        // Refine surplus masonry and ores directly from ingredients while preserving coal and kit reserves.
        uint coalId = economy.Items.TryGetByCode("coal", out ItemCatalogEntry? coalEntry) ? coalEntry.Id : 0U;
        foreach ((string code, int maxPerHour, bool usesCoal) in s_stockRefinementCrafts)
        {
            if (!economy.Items.TryGetByCode(code, out ItemCatalogEntry? refined))
            {
                continue;
            }

            for (int n = 0; n < maxPerHour; n++)
            {
                if (usesCoal && coalId != 0U && state.Stock.Count(coalId) <= CoalSmeltReserveFloor)
                {
                    break;
                }

                if (!workshop.TryCraftForStock(refined.Id, floor))
                {
                    break;
                }
            }
        }

        // Next craft potions, tonics, dungeon wards, lanterns and torches from surplus materials.
        foreach ((string code, int maxPerHour, bool allowHerbs) in s_stockConsumableCrafts)
        {
            if (!economy.Items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                continue;
            }

            for (int n = 0; n < maxPerHour; n++)
            {
                if (!workshop.TryBuyFromStock([(item.Id, 1L)], spareGoldOnly: true, resourceFloor: floor, allowVendorHerbs: allowHerbs))
                {
                    break;
                }
            }
        }

        // Finally buy stage consumables from the vendor out of spare gold.
        int stageLevel = Math.Clamp(level, 1, economy.Config.MaxLevel);
        PlayerModel model = economy.Config.PlayerModel;
        PlayerStage? stage = model.Stages.FirstOrDefault(s => s.MinLevel <= stageLevel && stageLevel <= s.MaxLevel);
        if (stage is null)
        {
            return;
        }

        InventoryContainer bag = new(PlayerInventoryLayout.BagLimit);
        foreach (ConsumableUse use in stage.Consumables)
        {
            if (use.PerHour > 0 && economy.Items.TryGetByCode(use.Item, out ItemCatalogEntry? item) &&
                economy.Prices.GetBuyPrice(item.Id, stageLevel) * use.PerHour <= purse.Spare())
            {
                _ = economy.Vendor.TryBuy(state.Wallet, bag, item.Id, use.PerHour, state.Tick, buyerLevel: stageLevel);
                bag.Clear();
            }
        }
    }
}
