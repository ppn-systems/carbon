// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// Scene-side controller for storage chests (ADR-072): mirrors the server's <see cref="ChestView"/> into the HUD,
/// closes the modal when another modal opens or the player walks out of reach, and translates clicks/drags into
/// bag/chest transfers.
/// </summary>
internal sealed class ChestInteraction(IWorldSession session, HudOverlayRenderer hud, TimeProvider? time = null)
{
    private const float DragThreshold = 6f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private int _pressedBagSlot = -1;
    private int _pressedChestSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;
    private bool _shown;
    private readonly ChestBulkTransfer _bulk = new(time ?? TimeProvider.System);

    /// <summary>Mirrors the active chest session into HUD state once per frame and closes when out of reach.</summary>
    public void Sync()
    {
        IChestSession storage = _session.Storage;
        if (storage.TryTakeAccessLost())
        {
            _hud.PushNotification(GameText.Get("chest.access_lost"), NoticeTone.Warning);
        }

        // ADR-123: the windows that count what is in the chests nearby, and the answer to a quick stack.
        storage.WatchStorage(
            _hud.PlayerWindow.IsOpen && _hud.PlayerWindow.ActiveTab == PlayerModalTab.Crafting ? StorageWatchPurpose.Crafting
            : _hud.State.IsBuildPaletteShown ? StorageWatchPurpose.Building
            : StorageWatchPurpose.None);
        if (storage.TryTakeQuickStack() is { } moved)
        {
            _hud.PushNotification(
                moved > 0 ? GameText.Plural("inventory.quick_stacked", moved) : GameText.Get("inventory.quick_stack_none"),
                moved > 0 ? NoticeTone.Info : NoticeTone.Warning);
        }

        ChestView? active = storage.Active;
        if (active is not null &&
            ((_shown && _hud.ChestWindow.Content is null) ||
             _hud.PlayerWindow.IsOpen ||
             _hud.ForgeWindow.IsOpen ||
             _hud.TradeWindow.Content is not null ||
             _hud.RepairWindow.IsOpen ||
             _hud.FurnaceWindow.Content is not null ||
             !StationWindowReach.CanStillReach(_session, active.TileX, active.TileY)))
        {
            storage.Close();
            active = null;
        }

        _hud.ChestWindow.Show(active);
        _shown = active is not null;
        if (active is null)
        {
            this.ResetDrag();
            _bulk.Stop();
            return;
        }

        if (_bulk.Kind != ChestBulkKind.None)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            if (_bulk.Step(active, bag, storage, _session.Items.Rules, _hud.State.Marks.Favorites) is { } reason)
            {
                _hud.PushNotification(GameText.Get(reason), NoticeTone.Warning);
            }
        }
    }

    /// <summary>Handles mouse input for the open chest window once per frame.</summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (_hud.ChestWindow.Content is not ChestView chest)
        {
            return;
        }

        CanvasPointer canvas = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        Vector2 mouse = canvas.Mouse;
        bool released = _wasDown && !input.LeftMouseDown;
        _wasDown = input.LeftMouseDown;
        ChestLayout layout = ChestLayout.For(canvas.Width, canvas.Height, chest.Capacity);
        ChestTarget target = layout.HitTest(mouse, out int index);
        if (input.RightClickPressed)
        {
            _bulk.Stop();
            this.MoveSome(chest, target, index, input.ShiftHeld);
            return;
        }

        if (input.LeftClickPressed)
        {
            _bulk.Stop();
            if (target is ChestTarget.TakeAll or ChestTarget.StoreMatching)
            {
                _bulk.Start(target == ChestTarget.TakeAll ? ChestBulkKind.TakeAll : ChestBulkKind.StoreMatching);
                return;
            }

            if (target == ChestTarget.Close || !layout.Window.Contains(mouse))
            {
                _hud.ChestWindow.Show(null);
                this.ResetDrag();
                return;
            }

            if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(index))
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

        if (input.LeftMouseDown)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            _hud.ChestWindow.DragBagSlot = _dragging ? _pressedBagSlot : -1;
            _hud.ChestWindow.DragChestSlot = _dragging ? _pressedChestSlot : -1;
            return;
        }

        if (released)
        {
            int fromBag = _pressedBagSlot;
            int fromChest = _pressedChestSlot;
            bool dragged = _dragging;
            this.ResetDrag();

            if (!dragged)
            {
                if (fromBag >= 0 && target == ChestTarget.BagSlot && index == fromBag)
                {
                    this.PutIntoChest(chest, fromBag, byte.MaxValue);
                }
                else if (fromChest >= 0 && target == ChestTarget.ChestSlot && index == fromChest)
                {
                    this.TakeFromChest(chest, fromChest, ushort.MaxValue);
                }
            }
            else
            {
                if (fromBag >= 0 && target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length)
                {
                    this.PutIntoChest(chest, fromBag, (byte)index);
                }
                else if (fromChest >= 0 && target == ChestTarget.BagSlot && (uint)index < PlayerInventoryLayout.BagLimit)
                {
                    this.TakeFromChest(chest, fromChest, (ushort)index);
                }
            }
        }
    }

    // Right click: one unit to the other side; with Shift half the stack.
    private void MoveSome(ChestView chest, ChestTarget target, int index, bool half)
    {
        if (target == ChestTarget.BagSlot && this.IsOccupiedBagSlot(index))
        {
            this.PutIntoChest(chest, index, byte.MaxValue, Portion(BagSlots.Read(_session, index).Quantity, half));
        }
        else if (target == ChestTarget.ChestSlot && (uint)index < (uint)chest.Slots.Length && !chest.Slots[index].IsEmpty)
        {
            this.TakeFromChest(chest, index, ushort.MaxValue, Portion(chest.Slots[index].Quantity, half));
        }
    }

    private static ushort Portion(int quantity, bool half) => (ushort)(half ? Math.Min(ushort.MaxValue, (quantity + 1) / 2) : 1);

    private void PutIntoChest(ChestView chest, int bagSlot, byte targetChestSlot, ushort quantity = 0)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        if (targetChestSlot == byte.MaxValue && !StackTransfer.HasRoom(chest.Slots, in item, _session.Items.Rules.GetMaxStackSize(item.ItemId)))
        {
            _hud.PushNotification(GameText.Get("chest.error.full"), NoticeTone.Warning);
            return;
        }

        _ = _session.Storage.TryPut(targetChestSlot, (ushort)bagSlot, quantity, (ushort)item.ItemId);
    }

    private void TakeFromChest(ChestView chest, int chestSlot, ushort targetBagSlot, ushort quantity = 0)
    {
        if ((uint)chestSlot >= (uint)chest.Slots.Length || chest.Slots[chestSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = chest.Slots[chestSlot];
        if (targetBagSlot == ushort.MaxValue)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            if (!StackTransfer.HasRoom(bag[..PlayerInventoryLayout.BagLimit], in item, _session.Items.Rules.GetMaxStackSize(item.ItemId)))
            {
                _hud.PushNotification(GameText.Get("chest.error.bag_full"), NoticeTone.Warning);
                return;
            }
        }

        _ = _session.Storage.TryTake((byte)chestSlot, targetBagSlot, quantity, (ushort)item.ItemId);
    }

    private bool IsOccupiedBagSlot(int bagSlot)
    {
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        return !bag[bagSlot].IsEmpty;
    }

    private void ResetDrag()
    {
        _pressedBagSlot = -1;
        _pressedChestSlot = -1;
        _dragging = false;
        _hud.ChestWindow.DragBagSlot = -1;
        _hud.ChestWindow.DragChestSlot = -1;
    }
}
