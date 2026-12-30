// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Economy.Crafting;

/// <summary>
/// Combines a craft with its station fee so ingredients, outputs and gold change together or not at all.
/// Wallets and inventories are only mutated on the world tick thread, so a fee checked with
/// <see cref="Wallet.CanAfford"/> is still payable after the inventory commit.
/// </summary>
public sealed class CraftingCheckout
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CraftingCheckout"/> class.
    /// </summary>
    /// <param name="prices">Price rules providing station fees and stack sizes.</param>
    public CraftingCheckout(PriceBook prices)
    {
        ArgumentNullException.ThrowIfNull(prices);
        this.Prices = prices;
    }

    /// <summary>Gets the price rules.</summary>
    public PriceBook Prices { get; }

    /// <summary>
    /// Crafts <paramref name="recipe"/> instantly and charges the station fee.
    /// </summary>
    /// <param name="wallet">Crafter wallet.</param>
    /// <param name="inventory">Crafter inventory.</param>
    /// <param name="recipe">Recipe.</param>
    /// <param name="context">Crafter state.</param>
    /// <param name="tick">Simulation tick.</param>
    /// <param name="slotLimit">Only the first <paramref name="slotLimit"/> slots are used (e.g. the bag, not equipped armor).</param>
    /// <param name="fromInventory">What the inventory pays when something else pays part of the ingredients (ADR-123); the fee stays <paramref name="recipe"/>'s.</param>
    /// <returns>The craft result; on failure nothing changed.</returns>
    public CraftOutcome TryCraft(
        Wallet wallet,
        InventoryContainer inventory,
        CraftingRecipe recipe,
        in CraftContext context,
        ulong tick = 0,
        int slotLimit = int.MaxValue,
        CraftingRecipe? fromInventory = null)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        long fee = this.Prices.GetCraftingFee(recipe);
        if (!wallet.CanAfford(CurrencyKind.Gold, fee))
        {
            CraftOutcome requirements = RecipeMatcher.CheckRequirements(recipe, context);
            return requirements.IsOk ? CraftOutcome.Fail(CraftError.InsufficientFunds) : requirements;
        }

        CraftOutcome result = RecipeMatcher.TryCraft(inventory, fromInventory ?? recipe, this.Prices.Items, context, slotLimit);
        if (result.IsOk)
        {
            _ = wallet.TrySpend(CurrencyKind.Gold, fee, CurrencyReason.CraftingFee, tick);
        }

        return result;
    }
}
