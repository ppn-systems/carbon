// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>The mouse in the storage chest window (ADR-072): clicks and drags become bag and chest transfers.</summary>
/// <param name="window">The chest window.</param>
/// <param name="toasts">Where a refusal is said.</param>
/// <param name="time">The clock that paces "take all" and "store matching".</param>
internal sealed class ChestGestures(ChestWindow window, ToastFeedWidget toasts, TimeProvider time)
{
    private const float DragThreshold = 6f;

    private int _pressedBagSlot = -1;
    private int _pressedChestSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;

    /// <summary>Gets the running "take all" or "store matching".</summary>
    public ChestBulkTransfer Bulk { get; } = new(time);

    public void Handle(IWorldSession session, ChestView chest, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        bool released = _wasDown && !input.LeftHeld;
        _wasDown = input.LeftHeld;
        ChestLayout layout = ChestLayout.For(input.ViewportWidth, input.ViewportHeight, chest.Capacity);
        ChestTarget target = layout.HitTest(mouse, out int index);
        if (input.RightPressed)
        {
            this.Bulk.Stop();
            this.MoveSome(session, chest, target, index, input.Shift);
            return;
        }

        if (input.LeftPressed)
        {
            this.Bulk.Stop();
            if (target is ChestTarget.TakeAll or ChestTarget.StoreMatching)
            {
                this.Bulk.Start(target == ChestTarget.TakeAll ? ChestBulkKind.TakeAll : ChestBulkKind.StoreMatching);
                return;
            }

            if (target == ChestTarget.Close || !layout.Window.Contains(mouse))
            {
                window.Show(null);
                this.Reset();
                return;
            }

            if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(session, index))
            {
                _pressedBagSlot = index;
                _pressedChestSlot = -1;
                _pressedAt = mouse;
                _dragging = false;
            }
            else if (target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length && !chest.Slots[index].IsEmpty)
            {
                _pressedChestSlot = index;
                _pressedBagSlot = -1;
                _pressedAt = mouse;
                _dragging = false;
            }

            return;
        }

        if (_pressedBagSlot < 0 && _pressedChestSlot < 0)
        {
            return;
        }

        if (input.LeftHeld)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            window.DragBagSlot = _dragging ? _pressedBagSlot : -1;
            window.DragChestSlot = _dragging ? _pressedChestSlot : -1;
            return;
        }

        if (released)
        {
            int fromBag = _pressedBagSlot;
            int fromChest = _pressedChestSlot;
            bool dragged = _dragging;
            this.Reset();

            if (!dragged)
            {
                if (fromBag >= 0 && target == ChestTarget.BagSlot && index == fromBag)
                {
                    this.PutIntoChest(session, chest, fromBag, byte.MaxValue);
                }
                else if (fromChest >= 0 && target == ChestTarget.ChestSlot && index == fromChest)
                {
                    this.TakeFromChest(session, chest, fromChest, ushort.MaxValue);
                }
            }
            else
            {
                if (fromBag >= 0 && target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length)
                {
                    this.PutIntoChest(session, chest, fromBag, (byte)index);
                }
                else if (fromChest >= 0 && target == ChestTarget.BagSlot && (uint)index < PlayerInventoryLayout.BagLimit)
                {
                    this.TakeFromChest(session, chest, fromChest, (ushort)index);
                }
            }
        }
    }

    // Right click: one unit to the other side; with Shift half the stack.
    private void MoveSome(IWorldSession session, ChestView chest, ChestTarget target, int index, bool half)
    {
        if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(session, index))
        {
            this.PutIntoChest(session, chest, index, byte.MaxValue, Portion(BagSlots.Read(session, index).Quantity, half));
        }
        else if (target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length && !chest.Slots[index].IsEmpty)
        {
            this.TakeFromChest(session, chest, index, ushort.MaxValue, Portion(chest.Slots[index].Quantity, half));
        }
    }

    private static ushort Portion(int quantity, bool half) => (ushort)(half ? Math.Min(ushort.MaxValue, (quantity + 1) / 2) : 1);

    private void PutIntoChest(IWorldSession session, ChestView chest, int bagSlot, byte targetChestSlot, ushort quantity = 0)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        if (targetChestSlot == byte.MaxValue && !StackTransfer.HasRoom(chest.Slots, in item, session.Items.Rules.GetMaxStackSize(item.ItemId)))
        {
            toasts.Push(GameText.Get("chest.error.full"), NoticeTone.Warning);
            return;
        }

        _ = session.Storage.TryPut(targetChestSlot, (ushort)bagSlot, quantity, (ushort)item.ItemId);
    }

    private void TakeFromChest(IWorldSession session, ChestView chest, int chestSlot, ushort targetBagSlot, ushort quantity = 0)
    {
        if ((uint)chestSlot >= (uint)chest.Slots.Length || chest.Slots[chestSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = chest.Slots[chestSlot];
        if (targetBagSlot == ushort.MaxValue)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            session.CopyInventorySlots(bag);
            if (!StackTransfer.HasRoom(bag[..PlayerInventoryLayout.BagLimit], in item, session.Items.Rules.GetMaxStackSize(item.ItemId)))
            {
                toasts.Push(GameText.Get("chest.error.bag_full"), NoticeTone.Warning);
                return;
            }
        }

        _ = session.Storage.TryTake((byte)chestSlot, targetBagSlot, quantity, (ushort)item.ItemId);
    }

    private bool IsOccupiedBagSlot(IWorldSession session, int bagSlot)
    {
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        return !bag[bagSlot].IsEmpty;
    }

    public void Reset()
    {
        _pressedBagSlot = -1;
        _pressedChestSlot = -1;
        _dragging = false;
        window.DragBagSlot = -1;
        window.DragChestSlot = -1;
    }
}
