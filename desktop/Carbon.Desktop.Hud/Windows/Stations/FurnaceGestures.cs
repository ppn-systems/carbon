// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Smelting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>
/// The mouse in the furnace window (ADR-053), with the press, drag and release rules of the trade window: a click on a bag
/// item loads it into the slot it belongs in (ore on top, fuel below), a drag drops it on the slot it is released over, and
/// a click on a furnace slot takes it back into the bag. A transfer the furnace cannot make (wrong item, the slot holds
/// another item or is full, no bag room) is refused here with a toast that says why, before anything is sent; the server
/// checks every transfer again.
/// </summary>
/// <param name="window">The furnace window.</param>
/// <param name="toasts">Where a refusal is said.</param>
internal sealed class FurnaceGestures(FurnaceWindow window, ToastFeedWidget toasts)
{
    /// <summary>UI: the cursor must travel this far (pixels) with the button held before a press becomes a drag.</summary>
    private const float DragThreshold = 6f;

    private int _pressedSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;

    /// <summary>Forgets a press or a drag the window no longer shows.</summary>
    public void Reset()
    {
        _pressedSlot = -1;
        _dragging = false;
        window.DragSlot = -1;
    }

    /// <summary>Handles the pointer over the open window, once a frame.</summary>
    public void Handle(IWorldInventoryView inventory, IFurnaceSession smelting, FurnaceView furnace, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        bool released = _wasDown && !input.LeftHeld;
        _wasDown = input.LeftHeld;
        FurnaceLayout layout = FurnaceLayout.For(input.ViewportWidth, input.ViewportHeight);
        FurnaceTarget target = layout.HitTest(mouse, out int bagIndex);
        if (input.LeftPressed)
        {
            if (target == FurnaceTarget.Close || !layout.Window.Contains(mouse))
            {
                window.Show(null);
                return;
            }

            this.OnPress(inventory, smelting, target, bagIndex, mouse, furnace);
            return;
        }

        if (_pressedSlot < 0)
        {
            return;
        }

        if (input.LeftHeld)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            window.DragSlot = _dragging ? _pressedSlot : -1;
            return;
        }

        if (released)
        {
            int slot = _pressedSlot;
            bool dragged = _dragging;
            _pressedSlot = -1;
            _dragging = false;
            window.DragSlot = -1;
            if (!dragged && target == FurnaceTarget.Bag && bagIndex == slot)
            {
                this.Load(inventory, smelting, slot, null);
            }
            else if (dragged && target is FurnaceTarget.Input or FurnaceTarget.Fuel)
            {
                this.Load(inventory, smelting, slot, target == FurnaceTarget.Input ? FurnaceSlot.Input : FurnaceSlot.Fuel);
            }
        }
    }

    private void OnPress(IWorldInventoryView inventory, IFurnaceSession smelting, FurnaceTarget target, int bagIndex, Vector2 mouse,
        FurnaceView furnace)
    {
        switch (target)
        {
            case FurnaceTarget.Bag:
                // Nothing happens on the press: the release decides between a click and a drag.
                _pressedSlot = bagIndex;
                _pressedAt = mouse;
                _dragging = false;
                return;
            case FurnaceTarget.Input when furnace.InputCount > 0:
                this.Take(inventory, smelting, FurnaceSlot.Input, furnace.InputItemId);
                return;
            case FurnaceTarget.Fuel when furnace.FuelCount > 0:
                this.Take(inventory, smelting, FurnaceSlot.Fuel, furnace.FuelItemId);
                return;
            case FurnaceTarget.Output when furnace.OutputCount > 0:
                this.Take(inventory, smelting, FurnaceSlot.Output, furnace.OutputItemId);
                return;
            case FurnaceTarget.None or FurnaceTarget.Close or FurnaceTarget.Input or FurnaceTarget.Fuel or FurnaceTarget.Output:
            default:
                return;
        }
    }

    private void Take(IWorldInventoryView inventory, IFurnaceSession smelting, FurnaceSlot slot, ushort itemId)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        if (TakeRefusal(bag, itemId, inventory.Items.Rules.GetMaxStackSize(itemId)) is string refusal)
        {
            toasts.Push(GameText.Get(refusal), NoticeTone.Warning);
            return;
        }

        _ = smelting.TryTake(slot, itemId);
    }

    /// <summary>Gets why the bag cannot take <paramref name="itemId"/> back (a text key); <see langword="null"/> when it can.</summary>
    internal static string? TakeRefusal(ReadOnlySpan<ItemSlot> bag, ushort itemId, int maxStack)
    {
        ItemSlot unit = new(itemId, 1);
        ReadOnlySpan<ItemSlot> slots = bag[..Math.Min(PlayerInventoryLayout.BagLimit, bag.Length)];
        return StackTransfer.HasRoom(slots, in unit, maxStack) ? null : "refusal.bag_full";
    }

    /// <summary>Gets why a furnace slot cannot take <paramref name="itemId"/> (a text key); <see langword="null"/> when it can.</summary>
    internal static string? PutRefusal(FurnaceView furnace, FurnaceSlot slot, ushort itemId, int maxStack)
    {
        (ushort heldId, ushort heldCount) = slot == FurnaceSlot.Input
            ? (furnace.InputItemId, furnace.InputCount)
            : (furnace.FuelItemId, furnace.FuelCount);
        return FurnaceSlotRules.Room(heldId, heldCount, itemId, maxStack) switch
        {
            FurnaceSlotCheck.OtherItem => "furnace.error.slot_taken",
            FurnaceSlotCheck.Full => "furnace.error.slot_full",
            FurnaceSlotCheck.Ok or FurnaceSlotCheck.NotSmeltable or FurnaceSlotCheck.NotFuel or FurnaceSlotCheck.OutputOnly or FurnaceSlotCheck.BagFull => null,
            _ => null,
        };
    }

    // Loads a bag stack: into the slot it was dropped on, or (a click) the slot it belongs in.
    private void Load(IWorldInventoryView inventory, IFurnaceSession smelting, int bagSlot, FurnaceSlot? dropped)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        SmeltingTable table = inventory.Items.Rules.RecipeCatalog.Smelting;
        FurnaceSlot? slot = dropped is FurnaceSlot wanted
            ? (FurnaceSlotRules.Accepts(wanted, item.ItemId, table) ? wanted : null)
            : FurnaceSlotRules.SlotFor(item.ItemId, table);
        string refusal = dropped switch
        {
            FurnaceSlot.Input => "furnace.error.not_smeltable",
            FurnaceSlot.Fuel => "furnace.error.not_fuel",
            FurnaceSlot.Output or null => "furnace.error.not_usable",
            _ => "furnace.error.not_usable",
        };

        if (slot is not FurnaceSlot target)
        {
            toasts.Push(GameText.Get(refusal), NoticeTone.Warning);
            return;
        }

        if (window.Content is FurnaceView furnace &&
            PutRefusal(furnace, target, (ushort)item.ItemId, inventory.Items.Rules.GetMaxStackSize((ushort)item.ItemId)) is string blocked)
        {
            toasts.Push(GameText.Get(blocked), NoticeTone.Warning);
            return;
        }

        _ = smelting.TryPut(target, (ushort)bagSlot, 0, (ushort)item.ItemId);
    }
}
