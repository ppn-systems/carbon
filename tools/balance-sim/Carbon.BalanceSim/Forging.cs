// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>The work on the weapon: forge attempts, their protection and enchantment lines, with the engine's rules.</summary>
internal sealed class Forging(
    BalanceProfile profile,
    GameEconomy economy,
    GearLadder ladder,
    CraftPlanner planner,
    CharacterState state,
    Purse purse,
    Workshop workshop,
    Wardrobe wardrobe,
    GameplayKey key)
{
    /// <summary>The character's account id in wallet and roll keys.</summary>
    public const ulong OwnerId = 1UL;

    private const int MaxForgeAttemptsPerHour = 12;
    private const int MaxEnchantsPerHour = 2;

    private readonly int[] _forgeTarget = new int[ladder.TierCount + 1];
    private readonly int[] _fullEnchant = new int[ladder.TierCount + 1];

    /// <summary>Gets the weapons the forge destroyed.</summary>
    public int Destroys { get; private set; }

    /// <summary>Gets the level at which a tier's weapon reached the forge target, or 0.</summary>
    /// <param name="tier">Tier.</param>
    /// <returns>Level.</returns>
    public int ForgeTargetLevel(int tier) => _forgeTarget[tier];

    /// <summary>Gets the level at which a tier's weapon was fully enchanted, or 0.</summary>
    /// <param name="tier">Tier.</param>
    /// <returns>Level.</returns>
    public int FullEnchantLevel(int tier) => _fullEnchant[tier];

    /// <summary>Gets the materials of the forge step the weapon waits for: none without a weapon or at the target.</summary>
    /// <returns>Item and units.</returns>
    public IReadOnlyList<(uint ItemId, long Quantity)> NextStepMaterials() => this.TryNextStep(out EnhancementStep? step) ? MaterialsOf(step) : [];

    private int TargetUpgrade => wardrobe.KitDone ? profile.ForgeTarget : Math.Min(5, profile.ForgeTarget);

    private bool TryNextStep([NotNullWhen(true)] out EnhancementStep? step)
    {
        ItemSlot weapon = state.Hero.Weapon;
        step = null;
        return wardrobe.WeaponTier > 0 && !weapon.IsEmpty && ItemEnhancementPolicy.GetUpgradeLevel(in weapon) < this.TargetUpgrade &&
            ItemEnhancementRules.TryGetStep(economy.ItemRules, in weapon, out step);
    }

    private static List<(uint ItemId, long Quantity)> MaterialsOf(EnhancementStep step)
    {
        List<(uint, long)> materials = [];
        foreach (Items.Crafting.RecipeIngredient material in step.MaterialSpan)
        {
            materials.Add((material.ItemId, material.Quantity));
        }

        return materials;
    }

    /// <summary>Forges the weapon towards the target, protected where a scroll can be had.</summary>
    public void Forge()
    {
        int tier = wardrobe.WeaponTier;
        for (int attempt = 0; attempt < MaxForgeAttemptsPerHour && tier > 0; attempt++)
        {
            if (!this.TryNextStep(out EnhancementStep? step))
            {
                return;
            }

            ItemSlot weapon = state.Hero.Weapon;
            uint protection = this.PickProtection(step);
            List<(uint, long)> wants = MaterialsOf(step);
            if (protection != 0U)
            {
                wants.Add((protection, 1L));
            }

            if (!workshop.TryBuy(wants, state.Hero.Level, step.Gold, farmMissing: wardrobe.WeaponTier == ladder.TierCount))
            {
                return;
            }

            InventoryContainer work = new(16);
            work.SetSlot(0, weapon);
            int slot = 1;
            foreach ((uint id, long quantity) in wants)
            {
                work.SetSlot(slot++, new ItemSlot(id, (int)quantity));
            }

            state.Tick++;
            DeterministicRandom random = ForgeEnhancer.CreateRandom(key, state.Tick, OwnerId, state.Tick);
            ForgeAttempt result = ForgeEnhancer.TryEnhance(economy.ItemRules, state.Wallet, work, 0, protection, ref random, state.Tick);
            if (result.Status != OpStatus.Ok)
            {
                throw new InvalidOperationException($"Forge refused with {result.Status} after the simulator paid for it.");
            }

            if (result.IsDestroyed)
            {
                this.Destroys++;
                wardrobe.LoseWeapon();
                return;
            }

            state.Equip(CharacterLoadout.WeaponSlot, work.GetSlot(0));
            if (result.NewLevel >= profile.ForgeTarget && _forgeTarget[tier] == 0)
            {
                _forgeTarget[tier] = state.Hero.Level;
            }
        }
    }

    /// <summary>Adds enchantment lines to the weapon, and to completed kit armour once the weapon is enchanted.</summary>
    public void Enchant()
    {
        int tier = wardrobe.WeaponTier;
        if (tier <= 0)
        {
            return;
        }

        EnchantmentCatalog catalog = economy.ItemRules.Enchantments;
        int weaponMaxLines = wardrobe.KitDone ? catalog.GetMaxLines(tier) : Math.Min(2, catalog.GetMaxLines(tier));
        for (int n = 0; n < MaxEnchantsPerHour; n++)
        {
            if (!this.TryNextEnchantTarget(catalog, tier, weaponMaxLines, out int slot, out ItemSlot piece, out int pieceTier))
            {
                return;
            }

            uint scroll = UpgradeCostModel.CheapestScroll(catalog, pieceTier);
            if (scroll == 0U || !this.TryTakeEnchantScroll(scroll, Enchanter.GetEnchantGold(economy.ItemRules, in piece), wardrobe.KitDone))
            {
                return;
            }

            InventoryContainer work = new(4);
            work.SetSlot(0, piece);
            work.SetSlot(1, new ItemSlot(scroll, 1));
            state.Tick++;
            DeterministicRandom random = Enchanter.CreateRandom(key, state.Tick, OwnerId, state.Tick);
            EnchantAttempt attempt = Enchanter.TryApply(
                economy.ItemRules,
                state.Wallet,
                work,
                new EnchantOrder(0, ExpectedItemId: 0U, EnchantAction.Enchant, ScrollItemId: scroll),
                ref random,
                state.Tick);
            state.Equip(slot, work.GetSlot(0));
            if (!attempt.IsOk)
            {
                state.Stock.Obtain(scroll, work.CountItem(scroll));
                return;
            }

            if (slot == CharacterLoadout.WeaponSlot && work.GetSlot(0).Enchantments.Count >= catalog.GetMaxLines(tier) && _fullEnchant[tier] == 0)
            {
                _fullEnchant[tier] = state.Hero.Level;
            }
        }
    }

    private bool TryNextEnchantTarget(EnchantmentCatalog catalog, int weaponTier, int weaponMaxLines, out int slot, out ItemSlot piece, out int pieceTier)
    {
        ItemSlot weapon = state.Hero.Weapon;
        if (!weapon.IsEmpty && weapon.Enchantments.Count < weaponMaxLines)
        {
            slot = CharacterLoadout.WeaponSlot;
            piece = weapon;
            pieceTier = weaponTier;
            return true;
        }

        if (wardrobe.KitDone)
        {
            foreach (int armorSlot in CharacterLoadout.ArmorSlots)
            {
                ItemSlot armor = state.Hero.Equipment.GetSlot(armorSlot);
                if (!armor.IsEmpty &&
                    economy.Items.TryGet(armor.ItemId, out Items.Definitions.ItemCatalogEntry? entry) &&
                    armor.Enchantments.Count < catalog.GetMaxLines(entry.Tier))
                {
                    slot = armorSlot;
                    piece = armor;
                    pieceTier = entry.Tier;
                    return true;
                }
            }
        }

        slot = 0;
        piece = ItemSlot.Empty;
        pieceTier = 0;
        return false;
    }

    /// <summary>Takes the scroll of one enchantment only when the wallet can pay for the enchantment too: both or neither.</summary>
    // With the kit done a scroll may be bought; before that only a stocked or home-made one is used, and 600 gold stays.
    public bool TryTakeEnchantScroll(uint scroll, long enchantGold, bool kitDone) => kitDone
        ? workshop.TryBuy([(scroll, 1L)], state.Hero.Level, enchantGold)
        : workshop.TryBuyFromStock([(scroll, 1L)], spareGoldOnly: true, keepGold: enchantGold + 600L);

    // The simulator's scroll policy (UpgradeCostModel.Protection), when the player can get the scroll.
    private uint PickProtection(EnhancementStep step)
    {
        uint scroll = UpgradeCostModel.Protection(economy.ItemRules, step);
        return scroll != 0U && planner.TryPlan(state.Stock, [(scroll, 1L)], state.Hero.Level, out CraftPlan plan) && plan.Gold <= purse.Spare() ? scroll : 0U;
    }
}
