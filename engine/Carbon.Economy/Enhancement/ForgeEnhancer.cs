// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Enhancement;

/// <summary>
/// Runs one forge enhancement attempt atomically (ADR-024): every precondition (gear, level, materials, gold, scroll) is
/// checked before anything is spent; then the gold fee, the materials and the scroll are taken exactly once, the server
/// rolls on its <see cref="DeterministicRandom"/> stream, and the outcome is written to the slot. The caller holds the
/// world lock, persists and replicates. Clients never roll.
/// </summary>
public static class ForgeEnhancer
{
    /// <summary>
    /// Derives the roll stream of one attempt from the server's secret roll key (ADR-026), the tick, the character and a
    /// per-world attempt counter, so two attempts never share a stream, a replay with the same key rolls the same outcome,
    /// and a client that knows the public world seed and the tick still cannot predict it.
    /// </summary>
    /// <param name="key">Secret roll key of the tick's epoch (server-only, never the world seed).</param>
    /// <param name="tick">Current server tick.</param>
    /// <param name="ownerId">Character or wallet owner id.</param>
    /// <param name="attemptNonce">Monotonic per-world attempt counter.</param>
    /// <returns>The roll stream.</returns>
    public static DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong ownerId, ulong attemptNonce) =>
        key.CreateRandom(GameplayDomain.Forge, tick, ownerId, attemptNonce);

    /// <summary>Says whether one attempt on the item in <paramref name="slotIndex"/> can run. Spends nothing.</summary>
    /// <param name="rules">Item rules holding the enhancement table.</param>
    /// <param name="wallet">Wallet that would pay the gold fee.</param>
    /// <param name="inventory">Inventory holding the item, materials and scroll.</param>
    /// <param name="slotIndex">Slot of the item.</param>
    /// <param name="protectionItemId">Scroll to spend, or <c>0</c>.</param>
    /// <param name="step">The attempt row, when the item can still be enhanced.</param>
    /// <param name="protection">The scroll, when one is picked and applies.</param>
    public static ForgeReadiness Examine(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        int slotIndex,
        uint protectionItemId,
        out EnhancementStep? step,
        out EnhancementProtection? protection)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        step = null;
        protection = null;
        if ((uint)slotIndex >= (uint)inventory.Capacity)
        {
            return ForgeReadiness.NotForgeable;
        }

        ItemSlot target = inventory.GetSlot(slotIndex);
        if (!ItemEnhancementPolicy.TryGetStep(rules, in target, out step))
        {
            return ForgeReadiness.NotForgeable;
        }

        if (protectionItemId != 0U)
        {
            if (!rules.Enhancement.TryGetProtection(protectionItemId, out EnhancementProtection scroll) || !scroll.AppliesTo(step))
            {
                return ForgeReadiness.ScrollMisfit;
            }

            protection = scroll;
        }

        // Every check before any spend, so a rejection changes nothing.
        return ItemEnhancementPolicy.CheckStock(inventory.Slots, step, protectionItemId) switch
        {
            EnhancementStock.MissingMaterial => ForgeReadiness.ShortOfMaterial,
            EnhancementStock.MissingProtection => ForgeReadiness.ShortOfProtection,
            EnhancementStock.Ok or _ => wallet.CanAfford(CurrencyKind.Gold, step.Gold) ? ForgeReadiness.Ready : ForgeReadiness.ShortOfGold,
        };
    }

    /// <summary>Gets the experience a success that leaves the item at <paramref name="newLevel"/> earns.</summary>
    public static uint ExperienceFor(byte newLevel) => (uint)(20 + (newLevel * 5));

    /// <summary>Attempts to enhance the item in <paramref name="slotIndex"/>.</summary>
    /// <param name="rules">Item rules holding the enhancement table.</param>
    /// <param name="wallet">Wallet charged the gold fee.</param>
    /// <param name="inventory">Inventory holding the item, materials and scroll.</param>
    /// <param name="slotIndex">Slot of the item.</param>
    /// <param name="protectionItemId">Scroll to spend, or <c>0</c>.</param>
    /// <param name="random">Server roll stream.</param>
    /// <param name="tick">Tick recorded on the wallet ledger.</param>
    /// <returns>What happened.</returns>
    public static ForgeAttempt TryEnhance(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        int slotIndex,
        uint protectionItemId,
        ref DeterministicRandom random,
        ulong tick = 0)
    {
        ForgeReadiness readiness = Examine(rules, wallet, inventory, slotIndex, protectionItemId, out EnhancementStep? step, out EnhancementProtection? protection);
        if (readiness != ForgeReadiness.Ready || step is null)
        {
            return ForgeAttempt.Rejected(readiness is ForgeReadiness.NotForgeable or ForgeReadiness.ScrollMisfit ? OpStatus.Invalid : OpStatus.Conflict);
        }

        ItemSlot target = inventory.GetSlot(slotIndex);
        long fee = step.Gold;
        if (fee > 0 && !wallet.TrySpend(CurrencyKind.Gold, fee, CurrencyReason.Enhancement, tick).IsOk)
        {
            return ForgeAttempt.Rejected(OpStatus.Conflict);
        }

        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length; i++)
        {
            _ = inventory.TryRemove(materials[i].ItemId, materials[i].Quantity);
        }

        if (protectionItemId != 0U)
        {
            _ = inventory.TryRemove(protectionItemId, 1);
        }

        byte previous = step.FromLevel;
        EnhancementOutcome outcome = step.Roll(ref random, protection);
        byte next = outcome switch
        {
            EnhancementOutcome.Success => (byte)(previous + 1),
            EnhancementOutcome.Downgrade => (byte)(previous - 1),
            EnhancementOutcome.Destroyed => 0,
            EnhancementOutcome.None or EnhancementOutcome.NoChange => previous,
            _ => previous,
        };

        ApplyOutcome(rules, inventory, slotIndex, in target, outcome, next);
        return new ForgeAttempt(OpStatus.Ok, outcome, target.ItemId, previous, next, fee, protectionItemId != 0U);
    }

    private static void ApplyOutcome(ItemRules rules, InventoryContainer inventory, int slotIndex, in ItemSlot target, EnhancementOutcome outcome, byte next)
    {
        switch (outcome)
        {
            case EnhancementOutcome.Destroyed:
                inventory.SetSlot(slotIndex, ItemSlot.Empty);
                break;
            case EnhancementOutcome.Success:
            case EnhancementOutcome.Downgrade:
                float maxDurability = rules.Items.TryGet(target.ItemId, out ItemArchetype? def)
                    ? ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, next)
                    : target.Durability;

                // A success restores the item to its new, higher maximum; a downgrade only caps it at the lower one.
                float durability = outcome == EnhancementOutcome.Success ? maxDurability : MathF.Min(target.Durability, maxDurability);
                inventory.SetSlot(slotIndex, ItemEnhancementPolicy.WithUpgradeLevel(in target, next) with { Durability = durability });
                break;
            case EnhancementOutcome.None:
            case EnhancementOutcome.NoChange:
            default:
                break;
        }
    }
}
