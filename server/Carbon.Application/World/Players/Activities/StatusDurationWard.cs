// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Combat;
using Carbon.Combat.Statuses.Config;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// How much shorter the poison, burn, frost, and blindness statuses a monster applies to a player last (ADR-052 ward
/// lines, light sources, and <c>dungeon_ward</c>). <see langword="default"/> shortens nothing.
/// </summary>
/// <param name="Poison">Reduction of <c>poisoned</c>.</param>
/// <param name="Burn">Reduction of <c>burning</c>.</param>
/// <param name="Frost">Reduction of <c>frostbite</c> and <c>slowed</c>.</param>
/// <param name="Blindness">Reduction of <c>blindness</c> from held/equipped light sources.</param>
/// <param name="HasDungeonWard">Whether <c>dungeon_ward</c> is active on the target (halves poison/bleeding/blindness/weakness).</param>
internal readonly record struct StatusDurationWard(
    float Poison,
    float Burn,
    float Frost,
    float Blindness = 0f,
    bool HasDungeonWard = false)
{
    private const float MaxReduction = 0.6f;

    /// <summary>Builds the ward of a player including cached light-source blindness ward and <c>dungeon_ward</c>.</summary>
    /// <param name="player">Target player.</param>
    /// <param name="hasDungeonWard">Whether <c>dungeon_ward</c> is active on the player.</param>
    /// <returns>The ward.</returns>
    public static StatusDurationWard Of(
        PlayerState player,
        bool hasDungeonWard = false)
    {
        ArgumentNullException.ThrowIfNull(player);
        return new(
            Math.Clamp(player.Enchants.Fraction(EnchantEffect.PoisonWardPercent), 0f, MaxReduction),
            Math.Clamp(player.Enchants.Fraction(EnchantEffect.BurnWardPercent), 0f, MaxReduction),
            Math.Clamp(player.Enchants.Fraction(EnchantEffect.FrostWardPercent), 0f, MaxReduction),
            player.BlindnessWard,
            hasDungeonWard);
    }

    /// <summary>Builds the ward from an enchant profile, inventory light sources, and <c>dungeon_ward</c> state.</summary>
    internal static StatusDurationWard Of(
        in EnchantProfile profile,
        InventoryContainer? inventory,
        byte selectedHotbarSlot,
        DefinitionRegistry<uint, ItemArchetype>? items,
        bool hasDungeonWard = false)
    {
        float blindnessReduction = ResolveBlindnessReduction(inventory, selectedHotbarSlot, items);
        return new(
            Math.Clamp(profile.Fraction(EnchantEffect.PoisonWardPercent), 0f, MaxReduction),
            Math.Clamp(profile.Fraction(EnchantEffect.BurnWardPercent), 0f, MaxReduction),
            Math.Clamp(profile.Fraction(EnchantEffect.FrostWardPercent), 0f, MaxReduction),
            blindnessReduction,
            hasDungeonWard);
    }

    /// <summary>Gets the duration multiplier of the status <paramref name="key"/>.</summary>
    /// <param name="key">Status key.</param>
    /// <returns>Duration multiplier in <c>(0..1]</c>.</returns>
    public float ScaleFor(string key)
    {
        float scale = key switch
        {
            StatusEffectKeys.Poisoned => 1f - this.Poison,
            StatusEffectKeys.Burning => 1f - this.Burn,
            StatusEffectKeys.Frostbite or StatusEffectKeys.Slowed => 1f - this.Frost,
            StatusEffectKeys.Blindness => 1f - this.Blindness,
            _ => 1f,
        };

        if (this.HasDungeonWard && key is StatusEffectKeys.Poisoned or StatusEffectKeys.Bleeding or StatusEffectKeys.Blindness or StatusEffectKeys.Weakness)
        {
            scale *= 0.5f;
        }

        return scale;
    }

    /// <summary>The duration of one application under this ward; <c>0</c> keeps the definition's duration.</summary>
    public float DurationOf(StatusEffectDefinition definition, float durationSeconds)
    {
        float scale = this.ScaleFor(definition.Key);
        if (scale >= 1f)
        {
            return durationSeconds;
        }

        float baseSeconds = durationSeconds > 0f ? durationSeconds : definition.DurationSeconds;
        return MathF.Max(0.1f, baseSeconds * scale);
    }

    /// <summary>Resolves the maximum blindness ward reduction from the held hotbar slot and accessory slots.</summary>
    internal static float ResolveBlindnessReduction(
        InventoryContainer? inventory,
        byte selectedHotbarSlot,
        DefinitionRegistry<uint, ItemArchetype>? items)
    {
        if (inventory is null || items is null)
        {
            return 0f;
        }

        float best = 0f;
        if (selectedHotbarSlot < inventory.Capacity)
        {
            best = MathF.Max(best, LightReductionForSlot(inventory, selectedHotbarSlot, items));
        }

        if (PlayerInventoryLayout.Accessory1Slot < inventory.Capacity)
        {
            best = MathF.Max(best, LightReductionForSlot(inventory, PlayerInventoryLayout.Accessory1Slot, items));
        }

        if (PlayerInventoryLayout.Accessory2Slot < inventory.Capacity)
        {
            best = MathF.Max(best, LightReductionForSlot(inventory, PlayerInventoryLayout.Accessory2Slot, items));
        }

        return best;
    }

    private static float LightReductionForSlot(
        InventoryContainer inventory,
        int slotIndex,
        DefinitionRegistry<uint, ItemArchetype> items)
    {
        ItemSlot slot = inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.Quantity <= 0 || !items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return 0f;
        }

        return Math.Clamp(def.BlindnessWard, 0f, 1f);
    }
}
