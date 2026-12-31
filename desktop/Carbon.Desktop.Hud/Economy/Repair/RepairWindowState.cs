// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Items.Containers;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>
/// The repair window's state and rules (ADR-028; split from <see cref="RepairModalWidget"/>, which only draws it): which
/// venue it is open for, the damaged items listed and the selected one, the scroll, the click handling, and the repair
/// request with its anvil animation. Needs no GL context; the <see cref="Windows.Stations.RepairWindow"/> owns it.
/// </summary>
public sealed class RepairWindowState
{
    private readonly List<ushort> _damaged = new(PlayerInventoryLayout.TotalCapacity);
    private readonly RepairRequirement[] _heldRows = new RepairRequirement[RepairPlan.MaxRequirements];
    private RepairPlan _heldPlan;
    private readonly UiScrollBar _scrollBar = new();
    private int _selectedSlot = -1;

    /// <summary>Gets the venue the window was last opened for, or <see cref="RepairVenue.None"/> before it ever was.</summary>
    public RepairVenue Venue { get; private set; }

    /// <summary>Gets the hammer-on-anvil animation.</summary>
    public RepairVfx Vfx { get; } = new();

    /// <summary>Starts the window over for <paramref name="venue"/>.</summary>
    /// <param name="venue">Station or blacksmith.</param>
    internal void Begin(RepairVenue venue)
    {
        this.Venue = venue;
        _scrollBar.Release();
        _ = this.Range.MoveTo(0);
    }

    /// <summary>Moves the open window to another venue in reach, keeping the chosen item.</summary>
    internal void ChangeVenue(RepairVenue venue) => this.Venue = venue;

    /// <summary>Chooses the first damaged item with <paramref name="itemId"/>, if any.</summary>
    internal void Choose(IWorldInventoryView inventory, uint itemId)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.Collect(inventory.Items.Rules.Repair, slots);
        foreach (ushort slot in _damaged)
        {
            if (slots[slot].ItemId == itemId)
            {
                _selectedSlot = slot;
                return;
            }
        }
    }

    /// <summary>
    /// Copies the fields the widget draws from, so a closing window can keep drawing its last view. Copies only fixed-size
    /// fields and a fixed array, so it does not allocate.
    /// </summary>
    /// <param name="source">The live window state to copy from.</param>
    internal void CopyDisplayFrom(RepairWindowState source)
    {
        this.Venue = source.Venue;
        _selectedSlot = source._selectedSlot;
        this.Range.Resize(source.Range.Total, RepairLayout.MaxRows);
        _ = this.Range.MoveTo(source.Range.First);
        _heldPlan = source._heldPlan;
        Array.Copy(source._heldRows, _heldRows, _heldRows.Length);
    }

    /// <summary>Advances the animation and picks up the server's answer.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="repair">The repair session.</param>
    public void Update(float dt, IRepairSession repair)
    {
        ArgumentNullException.ThrowIfNull(repair);
        this.Vfx.Update(dt, repair.ResultSerial, repair.LastResult.IsOk);
    }

    /// <summary>Handles a click: closes, selects an item, scrolls, or reports a repair button.</summary>
    public RepairTarget HandleClick(Vector2 mouse, IWorldInventoryView inventory, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        _scrollBar.Release();
        (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
        if (RepairLayout.CloseRect(ox, oy).Contains(mouse))
        {
            return RepairTarget.Close;
        }

        if (RepairLayout.FullButtonRect(ox, oy).Contains(mouse))
        {
            return RepairTarget.RepairFull;
        }

        if (RepairLayout.PartialButtonRect(ox, oy).Contains(mouse))
        {
            return RepairTarget.RepairPartial;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.Collect(inventory.Items.Rules.Repair, slots);
        if (_scrollBar.HandlePointer(RepairLayout.ScrollTrack(ox, oy), this.Range, mouse, pressed: true, down: true))
        {
            return RepairTarget.Consumed;
        }

        for (int i = this.Range.First; i < this.Range.First + RepairLayout.MaxRows && i < _damaged.Count; i++)
        {
            if (RepairLayout.ItemRowRect(ox, oy, i - this.Range.First).Contains(mouse))
            {
                if (!this.Vfx.IsActive)
                {
                    _selectedSlot = _damaged[i];
                }

                return RepairTarget.Consumed;
            }
        }

        return RepairTarget.None;
    }

    /// <summary>Scrolls the list by <paramref name="notches"/> rows; down is positive.</summary>
    public void Scroll(int notches) => _ = this.Range.Step(notches);

    /// <summary>Follows a held scroll bar.</summary>
    public void Drag(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
        if (_scrollBar.IsDragging)
        {
            _ = _scrollBar.HandlePointer(RepairLayout.ScrollTrack(ox, oy), this.Range, mouse, pressed: false, down: true);
        }
    }

    /// <summary>
    /// Sends the repair of the selected item when the window shows every requirement met, and starts the animation.
    /// </summary>
    /// <param name="inventory">The bag.</param>
    /// <param name="economy">The purse.</param>
    /// <param name="repair">The repair session.</param>
    /// <param name="partial">Whether to repair only as far as the bag and wallet pay.</param>
    /// <returns><see langword="true"/> when a request was sent.</returns>
    public bool TryStart(IWorldInventoryView inventory, IWorldEconomyView economy, IRepairSession repair, bool partial)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(repair);
        if (this.Vfx.IsActive || repair.IsPending)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        Span<RepairRequirement> rows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan plan = this.BuildPlan(inventory, economy, slots, rows, partial);
        if (!plan.HasItem || !plan.CanRepair || (partial && !plan.IsPartial) ||
            !repair.TryRepair((ushort)plan.SlotIndex, (ushort)plan.ItemId, (byte)plan.Quote.Steps, this.Venue))
        {
            return false;
        }

        this.Hold(in plan, rows);
        RepairQuote quote = plan.Quote;
        this.Vfx.Begin(quote.Durability / quote.MaxDurability, quote.NewDurability / quote.MaxDurability);
        return true;
    }

    /// <summary>
    /// Shows the animation on the first damaged item for screenshot review (<c>CARBON_REPAIR_PREVIEW</c>): the work, or a
    /// success when <paramref name="success"/>, at <paramref name="seconds"/>. Visual only; nothing is sent.
    /// </summary>
    /// <returns><see langword="false"/> when no item is damaged.</returns>
    public bool Preview(IWorldInventoryView inventory, IWorldEconomyView economy, bool success, float seconds, bool freeze)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        Span<RepairRequirement> rows = stackalloc RepairRequirement[RepairPlan.MaxRequirements];
        RepairPlan plan = this.BuildPlan(inventory, economy, slots, rows, partial: false);
        if (!plan.HasItem)
        {
            return false;
        }

        this.Hold(in plan, rows);
        RepairQuote quote = plan.Quote;
        this.Vfx.Preview(success, quote.Durability / quote.MaxDurability, quote.NewDurability / quote.MaxDurability, seconds, freeze);
        return true;
    }

    // Keeps the plan the animation plays, so the window still shows the item after the server repaired it.
    private void Hold(in RepairPlan plan, ReadOnlySpan<RepairRequirement> rows)
    {
        _heldPlan = plan;
        rows[..plan.RequirementCount].CopyTo(_heldRows);
    }

    /// <summary>Gets the damaged items listed, equipped first, as of the last plan.</summary>
    internal IReadOnlyList<ushort> Damaged => _damaged;

    /// <summary>Gets how far the list is scrolled.</summary>
    internal ScrollRange Range { get; } = new();

    /// <summary>Gets the list's scroll bar: the one that takes the pointer is the one that is drawn.</summary>
    internal UiScrollBar ScrollBar => _scrollBar;

    /// <summary>Gets the slot of the item the window shows, or <c>-1</c>.</summary>
    internal int SelectedSlot => _selectedSlot;

    /// <summary>Gets the plan the animation plays (see <see cref="Hold"/>) while it plays.</summary>
    /// <param name="rows">Receives the held plan's requirements.</param>
    /// <param name="plan">The held plan.</param>
    /// <returns><see langword="true"/> while the animation plays an item it was started on.</returns>
    internal bool TryGetHeldPlan(Span<RepairRequirement> rows, out RepairPlan plan)
    {
        plan = _heldPlan;
        if (!this.Vfx.IsActive || !_heldPlan.HasItem)
        {
            return false;
        }

        _heldRows.AsSpan(0, plan.RequirementCount).CopyTo(rows);
        return true;
    }

    private void Collect(RepairTable table, ReadOnlySpan<ItemSlot> slots)
    {
        RepairPlan.CollectDamaged(table, slots, _damaged);
        this.Range.Resize(_damaged.Count, RepairLayout.MaxRows);
    }

    // The plan of the selected item (the first damaged one when nothing valid is selected).
    internal RepairPlan BuildPlan(IWorldInventoryView inventory, IWorldEconomyView economy, Span<ItemSlot> slots, Span<RepairRequirement> rows, bool partial)
    {
        inventory.CopyInventorySlots(slots);
        RepairTable table = inventory.Items.Rules.Repair;
        this.Collect(table, slots);
        if ((_selectedSlot < 0 || !this.Vfx.IsActive) && (_selectedSlot < 0 || !_damaged.Contains((ushort)_selectedSlot)))
        {
            _selectedSlot = _damaged.Count > 0 ? _damaged[0] : -1;
        }

        return RepairPlan.Build(table, slots, _selectedSlot, this.Venue, economy.GetRepairStationTier(this.Venue), economy.LocalPlayerGold, partial, rows);
    }
}
