// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>
/// The presses on the bag's slots and the stack they pick up: a drag or two clicks move it, a press beside the window
/// drops it, Shift and the right button quick move, Ctrl splits and Alt marks a favourite (ADR-020).
/// </summary>
internal sealed class BagDrag(InventoryTab tab, BagRequests requests, ToastFeedWidget toasts)
{
    private Vector2 _pressedAt;
    private bool _holding;

    /// <summary>Puts the carried stack back without a request.</summary>
    public void PutDown()
    {
        tab.CarriedSlot = -1;
        _holding = false;
    }

    /// <summary>Takes this frame's input on the slots, in canvas units.</summary>
    public void Handle(IWorldSession session, in HudWindowInput input)
    {
        if (tab.CarriedSlot < 0)
        {
            this.PickUp(session, in input);
        }
        else if (_holding)
        {
            this.Release(session, in input);
        }
        else
        {
            this.Place(session, in input);
        }
    }

    /// <summary>"Hover a slot and press 1..9" puts that item on the hotbar slot; returns whether the key was used.</summary>
    public bool TryBindToHotbar(IWorldSession session, ushort hovered, byte hotbarIndex)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        if (!InventoryActionPolicy.TryResolveHotbarBind(slots, hovered, hotbarIndex, out ushort from, out ushort to))
        {
            return hovered < slots.Length && !slots[hovered].IsEmpty;
        }

        this.PutDown();
        _ = session.Bag.TryMoveInventorySlot(from, to);
        return true;
    }

    private void PickUp(IWorldSession session, in HudWindowInput input)
    {
        if (input.LeftPressed)
        {
            if (!tab.IsOverBag(input.Mouse, input.ViewportWidth, input.ViewportHeight))
            {
                tab.CloseWindow();
                return;
            }

            if (tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort slot))
            {
                this.Press(session, in input, slot);
            }
        }
        else if (input.RightPressed && tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort right))
        {
            _ = session.Bag.TryQuickMoveInventorySlot(right);
        }
    }

    private void Press(IWorldSession session, in HudWindowInput input, ushort slot)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        bool filled = slot < slots.Length && !slots[slot].IsEmpty;
        if (input.Alt)
        {
            if (filled)
            {
                _ = tab.Marks.ToggleFavorite(slots[slot].ItemId);
            }
        }
        else if (input.Ctrl && slot < slots.Length)
        {
            if (!tab.Question.OpenSplit(slot, in slots[slot]))
            {
                toasts.Push(GameText.Get("inventory.split.needs_stack"), NoticeTone.Warning);
            }
        }
        else if (input.Shift)
        {
            _ = session.Bag.TryQuickMoveInventorySlot(slot);
        }
        else if (filled)
        {
            tab.CarriedSlot = slot;
            _pressedAt = input.Mouse;
            _holding = true;
        }
    }

    // The button that picked the stack up is still down, or has just been let go.
    private void Release(IWorldSession session, in HudWindowInput input)
    {
        if (input.LeftHeld)
        {
            return;
        }

        _holding = false;
        if (!tab.IsOverBag(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            this.DropAll(session);
        }
        else if (tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort slot) && slot != tab.CarriedSlot)
        {
            _ = session.Bag.TryMoveInventorySlot((ushort)tab.CarriedSlot, slot);
            this.PutDown();
        }
        else if (Vector2.DistanceSquared(input.Mouse, _pressedAt) > 36f)
        {
            this.PutDown();
        }
    }

    // Carried by a click: the next one puts it in a slot, drops it beside the window or lets it go.
    private void Place(IWorldSession session, in HudWindowInput input)
    {
        bool inside = tab.IsOverBag(input.Mouse, input.ViewportWidth, input.ViewportHeight);
        if (input.LeftPressed)
        {
            if (!inside)
            {
                this.DropAll(session);
                return;
            }

            if (tab.TryHitSlot(input.Mouse, input.ViewportWidth, input.ViewportHeight, out ushort slot) && slot != tab.CarriedSlot)
            {
                _ = session.Bag.TryMoveInventorySlot((ushort)tab.CarriedSlot, slot);
            }

            this.PutDown();
        }
        else if (input.RightPressed)
        {
            if (inside)
            {
                this.PutDown();
            }
            else
            {
                this.DropOneBeside(session);
            }
        }
    }

    private void DropAll(IWorldSession session)
    {
        int slot = tab.CarriedSlot;
        this.PutDown();
        _ = requests.Drop(session, session.Bag, slot, -1);
    }

    // The rest of the stack stays on the pointer; the last one and a question let it go.
    private void DropOneBeside(IWorldSession session)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        int quantity = tab.CarriedSlot < slots.Length ? slots[tab.CarriedSlot].Quantity : 0;
        if (requests.Drop(session, session.Bag, tab.CarriedSlot, 1) || quantity <= 1)
        {
            this.PutDown();
        }
    }
}
