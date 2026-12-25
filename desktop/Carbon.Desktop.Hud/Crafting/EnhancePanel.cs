// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using static Carbon.Desktop.Hud.Crafting.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The rules of the forge window's enhance tab (ADR-024): the protection scroll picked, the odds the synced tables give,
/// what the next attempt spends and why it cannot start. <see cref="EnhanceView"/> draws them; the server rolls.
/// </summary>
internal sealed class EnhancePanel
{
    private readonly ForgeEnhancementVfx _vfx;
    private int _protectionChoice = -1;

    public EnhancePanel(ForgeEnhancementVfx vfx) => _vfx = vfx;

    /// <summary>Gets the picked protection chip; -1 is no scroll.</summary>
    internal int ProtectionChoice => _protectionChoice;

    /// <summary>Gets the upgrade the forge would work on <paramref name="item"/>, when it can take one.</summary>
    internal static EnhancementStep? NextStep(ItemRules rules, in ItemSlot item) =>
        ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step) ? step : null;

    /// <summary>Gets whether protection chip <paramref name="index"/> (-1: no scroll) can be picked for a risky step.</summary>
    internal static bool CanPickProtection(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots, int index) =>
        index < 0 || (table.Protections[index].AppliesTo(step) && InventoryContainer.CountItem(slots, table.Protections[index].ItemId) > 0);

    /// <summary>Returns the odds the server rolls for <paramref name="step"/>: with the picked scroll, when it applies and is carried.</summary>
    internal (int Success, int NoChange, int Downgrade, int Destroy) Odds(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        EnhancementTable.GetOdds(step, this.PickedScroll(table, step) is { } scroll && InventoryContainer.CountItem(slots, scroll.ItemId) > 0 ? scroll : null);

    /// <summary>Gets whether the picked scroll applies to <paramref name="step"/> and none is carried.</summary>
    internal bool IsScrollMissing(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        this.PickedScroll(table, step) is { } scroll && InventoryContainer.CountItem(slots, scroll.ItemId) <= 0;

    /// <summary>Gets whether the forge button is drawn enabled.</summary>
    internal bool CanForge(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step) =>
        !_vfx.IsActive && step is not null && this.Reason(table, economy, slots, step) is null;

    /// <summary>Gets the text key of why the forge cannot start, or <see langword="null"/> when it can or is busy.</summary>
    internal string? Reason(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step)
    {
        if (_vfx.IsActive || step is null)
        {
            return null;
        }

        return !economy.IsNearForgeStation() ? "forge.station_missing"
            : this.IsScrollMissing(table, step, slots) ? "forge.no_scroll"
            : ItemEnhancementPolicy.CheckStock(slots, step, this.PickedScroll(table, step)?.ItemId ?? 0U) != EnhancementStock.Ok ? "forge.missing_materials"
            : economy.LocalPlayerGold < step.Gold ? "forge.not_enough_gold"
            : null;
    }

    /// <summary>Gives the protection scroll the next attempt spends (0: none); false when the one picked is not carried.</summary>
    public bool TryResolveProtection(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot item, out ushort scrollItemId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        scrollItemId = 0;
        if (!ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step) || this.PickedScroll(rules.Enhancement, step) is not { } scroll)
        {
            return true;
        }

        if (InventoryContainer.CountItem(slots, scroll.ItemId) <= 0)
        {
            return false;
        }

        scrollItemId = (ushort)scroll.ItemId;
        return true;
    }

    /// <summary>Picks the protection chip under <paramref name="mouse"/>.</summary>
    public bool HandleClick(Vector2 mouse, float ox, float oy, EnhancementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        for (int i = -1; i < table.Protections.Length; i++)
        {
            if (GetProtectionRect(ox, oy, i, table.Protections.Length).Contains(mouse))
            {
                _protectionChoice = i;
                return true;
            }
        }

        return false;
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, in ItemSlot item, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(world);
        EnhancementTable table = world.Items.Rules.Enhancement;
        EnhancementStep? step = NextStep(world.Items.Rules, in item);
        if (step is { IsRisky: true })
        {
            for (int i = -1; i < table.Protections.Length; i++)
            {
                if (CanPickProtection(table, step, slots, i))
                {
                    targets.Add(GetProtectionRect(ox, oy, i, table.Protections.Length));
                }
            }
        }

        if (this.CanForge(table, world, slots, step))
        {
            targets.Add(GetForgeButtonRect(ox, oy));
        }
    }

    /// <summary>Gets the picked scroll, when it applies to <paramref name="step"/>.</summary>
    internal EnhancementProtection? PickedScroll(EnhancementTable table, EnhancementStep step) =>
        _protectionChoice >= 0 && _protectionChoice < table.Protections.Length && table.Protections[_protectionChoice].AppliesTo(step)
            ? table.Protections[_protectionChoice]
            : null;
}
