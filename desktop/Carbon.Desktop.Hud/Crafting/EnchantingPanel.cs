// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using static Carbon.Desktop.Hud.Crafting.EnchantingLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// What the enchant tab of the forge window (ADR-052) holds: the picked scroll and line, and whether the action can run.
/// <see cref="EnchantingView"/> draws it. The server validates, spends and rolls everything.
/// </summary>
internal sealed class EnchantingPanel
{
    private int _shownSlot = -1;
    private uint _seenSerial;
    private bool _serialSeeded;

    /// <summary>Gets what moves on the tab.</summary>
    public EnchantingEffects Effects { get; } = new();

    /// <summary>Gets a value indicating whether a request is waiting for the server.</summary>
    public bool IsPending => this.Effects.IsPending;

    /// <summary>Gets the line picked for a cleanse or reroll (<c>-1</c> = none).</summary>
    public int SelectedLine { get; private set; } = -1;

    /// <summary>Gets the picked scroll choice.</summary>
    public int Choice { get; private set; }

    /// <summary>Gets the action the picked scroll performs.</summary>
    public EnchantAction Action => this.Choice switch
    {
        3 => EnchantAction.Cleanse,
        4 => EnchantAction.Reroll,
        _ => EnchantAction.Enchant,
    };

    /// <summary>Gets the scroll item of choice <paramref name="choice"/> (0 when the config has none).</summary>
    public static uint ChoiceScroll(EnchantmentCatalog catalog, int choice)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return choice switch
        {
            0 => catalog.GetScrollItemId(ScrollGrade.Minor),
            1 => catalog.GetScrollItemId(ScrollGrade.Greater),
            2 => catalog.GetScrollItemId(ScrollGrade.Ancient),
            3 => catalog.CleansingScrollId,
            4 => catalog.RerollScrollId,
            _ => 0U,
        };
    }

    public static int Carried(IWorldInventoryView inventory, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        return InventoryContainer.CountItem(slots[..PlayerInventoryLayout.BagLimit], itemId);
    }

    /// <summary>Shows another item, or none (<c>-1</c>): the picked line and the running effects belonged to the one before.</summary>
    public void Show(int slot)
    {
        _shownSlot = slot;
        this.SelectedLine = -1;
        this.Effects.Clear();
    }

    /// <summary>Advances the effects and picks up a new server result.</summary>
    public void Update(float dt, IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        uint serial = economy.Forge.EnchantResultSerial;
        if (!_serialSeeded)
        {
            _seenSerial = serial;
            _serialSeeded = true;
        }

        this.Effects.Update(dt);
        if (serial == _seenSerial)
        {
            return;
        }

        _seenSerial = serial;
        this.Effects.EndPending();

        // An answer about an item that is no longer shown plays nothing on the one that is.
        EnchantOutcomeView result = economy.Forge.LastEnchantResult;
        if (result.SlotIndex != _shownSlot)
        {
            return;
        }

        this.Effects.Play(result);
        if (result.Succeeded && result.Action == EnchantAction.Cleanse)
        {
            this.SelectedLine = -1;
        }
    }

    /// <summary>Marks a request as sent (the rune circle spins until the result arrives).</summary>
    public void BeginPending() => this.Effects.BeginPending();

    /// <summary>Picks scroll choice <paramref name="choice"/>.</summary>
    public void Pick(int choice) => this.Choice = Math.Clamp(choice, 0, ChoiceCount - 1);

    /// <summary>Gets the scroll item of the picked choice.</summary>
    public uint ResolveScroll(ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return ChoiceScroll(rules.Enchantments, this.Choice);
    }

    /// <summary>Gets the gold the picked action takes on <paramref name="target"/>.</summary>
    public long Price(ItemRules rules, in ItemSlot target)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (target.IsEmpty)
        {
            return 0;
        }

        int tier = rules.GetItemTier(target.ItemId);
        int applied = target.Enchantments.AppliedCount;
        return this.Action == EnchantAction.Enchant ? rules.Enchantments.Cost.GetEnchantGold(tier, applied) : rules.Enchantments.Cost.GetServiceGold(tier, applied);
    }

    /// <summary>
    /// Handles a click inside the work card: a scroll or a line pick is consumed; the action button returns
    /// <see langword="true"/> in <paramref name="submit"/> when the picked action can run on the item.
    /// </summary>
    public bool HandleClick(Vector2 mouse, float ox, float oy, IWorldReadModel world, in ItemSlot target, out bool submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = false;
        for (int i = 0; i < ChoiceCount; i++)
        {
            if (ChoiceRect(ox, oy, i).Contains(mouse))
            {
                this.Pick(i);
                return true;
            }
        }

        int lines = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(ox, oy, i).Contains(mouse))
            {
                this.SelectedLine = i < lines ? i : -1;
                return true;
            }
        }

        if (ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse))
        {
            submit = this.CanAct(world, world, in target);
            return true;
        }

        return false;
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, in ItemSlot item, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(world);
        for (int i = 0; i < item.Enchantments.Count; i++)
        {
            targets.Add(LineRect(ox, oy, i));
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            targets.Add(ChoiceRect(ox, oy, i));
        }

        if (this.CanAct(world, world, in item))
        {
            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }
    }

    // The button's rule, for the click, the drawing and the keyboard focus.
    internal bool CanAct(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target) =>
        !this.IsPending && !target.IsEmpty && this.Reason(inventory, economy, in target) is null;

    /// <summary>Gets the text key of why the picked action cannot run on <paramref name="target"/> (the server re-checks).</summary>
    internal string? Reason(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ItemRules rules = inventory.Items.Rules;
        if (target.IsEmpty || !rules.Items.TryGet(target.ItemId, out ItemArchetype? item))
        {
            return "forge.no_gear";
        }

        if (!economy.IsNearForgeStation())
        {
            return "forge.station_missing";
        }

        EnchantmentCatalog catalog = rules.Enchantments;
        uint scroll = this.ResolveScroll(rules);
        if (scroll == 0U || Carried(inventory, scroll) < 1)
        {
            return "enchanting.no_scroll";
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        if (this.Action != EnchantAction.Enchant)
        {
            return this.SelectedLine < 0 || this.SelectedLine >= lines.Count ? "enchanting.pick_line"
                : economy.LocalPlayerGold < this.Price(rules, in target) ? "forge.not_enough_gold"
                : null;
        }

        return !catalog.ScrollReachesTier(scroll, tier) ? "enchanting.scroll.too_weak"
            : lines.Count >= catalog.GetMaxLines(tier) ? "enchanting.cap_reached"
            : EnchantPool.PoolWeight(catalog, item, tier, in lines) <= 0 ? "enchanting.pool_empty"
            : economy.LocalPlayerGold < this.Price(rules, in target) ? "forge.not_enough_gold"
            : null;
    }
}
