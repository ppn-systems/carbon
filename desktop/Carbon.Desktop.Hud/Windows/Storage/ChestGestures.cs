// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The mouse in the storage chest window (ADR-072): clicks and drags become bag and chest transfers.</summary>
/// <param name="window">The chest window.</param>
/// <param name="bulk">The window's "take all" and "store matching", which a press starts and stops.</param>
/// <param name="toasts">Where a refusal is said.</param>
internal sealed class ChestGestures(ChestWindow window, ChestBulkTransfer bulk, ToastFeedWidget toasts)
{
    private const float DragThreshold = 6f;

    private int _pressedBagSlot = -1;
    private int _pressedChestSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;

    public void Handle(IWorldInventoryView inventory, IChestSession storage, ChestView chest, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        bool released = _wasDown && !input.LeftHeld;
        _wasDown = input.LeftHeld;
        ChestLayout layout = ChestLayout.For(input.ViewportWidth, input.ViewportHeight, chest.Capacity);
        ChestTarget target = layout.HitTest(mouse, out int index);
        if (input.RightPressed)
        {
            bulk.Stop();
            this.MoveSome(inventory, storage, chest, target, index, input.Shift);
            return;
        }

        if (input.LeftPressed)
        {
            bulk.Stop();
            if (target is ChestTarget.TakeAll or ChestTarget.StoreMatching)
            {
                bulk.Start(target == ChestTarget.TakeAll ? ChestBulkKind.TakeAll : ChestBulkKind.StoreMatching);
                return;
            }

            if (target == ChestTarget.Close || !layout.Window.Contains(mouse))
            {
                window.Show(null);
                this.Reset();
                return;
            }

            if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(inventory, index))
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
                    this.PutIntoChest(inventory, storage, chest, fromBag, byte.MaxValue);
                }
                else if (fromChest >= 0 && target == ChestTarget.ChestSlot && index == fromChest)
                {
                    this.TakeFromChest(inventory, storage, chest, fromChest, ushort.MaxValue);
                }
            }
            else
            {
                if (fromBag >= 0 && target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length)
                {
                    this.PutIntoChest(inventory, storage, chest, fromBag, (byte)index);
                }
                else if (fromChest >= 0 && target == ChestTarget.BagSlot && (uint)index < PlayerInventoryLayout.BagLimit)
                {
                    this.TakeFromChest(inventory, storage, chest, fromChest, (ushort)index);
                }
            }
        }
    }

    // Right click: one unit to the other side; with Shift half the stack.
    private void MoveSome(IWorldInventoryView inventory, IChestSession storage, ChestView chest, ChestTarget target, int index, bool half)
    {
        if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(inventory, index))
        {
            this.PutIntoChest(inventory, storage, chest, index, byte.MaxValue, Portion(BagSlots.Read(inventory, index).Quantity, half));
        }
        else if (target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length && !chest.Slots[index].IsEmpty)
        {
            this.TakeFromChest(inventory, storage, chest, index, ushort.MaxValue, Portion(chest.Slots[index].Quantity, half));
        }
    }

    private static ushort Portion(int quantity, bool half) => (ushort)(half ? Math.Min(ushort.MaxValue, (quantity + 1) / 2) : 1);

    private void PutIntoChest(IWorldInventoryView inventory, IChestSession storage, ChestView chest, int bagSlot, byte targetChestSlot,
        ushort quantity = 0)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        if (targetChestSlot == byte.MaxValue && !StackTransfer.HasRoom(chest.Slots, in item, inventory.Items.Rules.GetMaxStackSize(item.ItemId)))
        {
            toasts.Push(GameText.Get("chest.error.full"), NoticeTone.Warning);
            return;
        }

        _ = storage.TryPut(targetChestSlot, (ushort)bagSlot, quantity, (ushort)item.ItemId);
    }

    private void TakeFromChest(IWorldInventoryView inventory, IChestSession storage, ChestView chest, int chestSlot, ushort targetBagSlot,
        ushort quantity = 0)
    {
        if ((uint)chestSlot >= (uint)chest.Slots.Length || chest.Slots[chestSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = chest.Slots[chestSlot];
        if (targetBagSlot == ushort.MaxValue)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(bag);
            if (!StackTransfer.HasRoom(bag[..PlayerInventoryLayout.BagLimit], in item, inventory.Items.Rules.GetMaxStackSize(item.ItemId)))
            {
                toasts.Push(GameText.Get("chest.error.bag_full"), NoticeTone.Warning);
                return;
            }
        }

        _ = storage.TryTake((byte)chestSlot, targetBagSlot, quantity, (ushort)item.ItemId);
    }

    private bool IsOccupiedBagSlot(IWorldInventoryView inventory, int bagSlot)
    {
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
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
