// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// Scene-side controller for storage chests (ADR-072): mirrors the server's <see cref="ChestView"/> into the HUD,
/// closes the modal when another modal opens or the player walks out of reach, and translates clicks/drags into
/// bag/chest transfers.
/// </summary>
internal sealed class ChestInteraction(IWorldSession session, HudOverlayRenderer hud)
{
    private const float DragThreshold = 6f;
    private const float CloseSlackTiles = 0.5f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private int _pressedBagSlot = -1;
    private int _pressedChestSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;
    private bool _shown;

    /// <summary>Mirrors the active chest session into HUD state once per frame and closes when out of reach.</summary>
    public void Sync()
    {
        IChestSession storage = _session.Storage;
        if (storage.TryTakeOpenFailure() == OpStatus.Forbidden)
        {
            _hud.PushNotification(GameText.Get("chest.locked_by_boss"), NoticeTone.Warning);
        }

        ChestView? active = storage.Active;
        if (active is not null &&
            ((_shown && _hud.State.Chest is null) ||
             _hud.State.ShowPlayerModal ||
             _hud.State.ShowForgeModal ||
             _hud.State.Trader is not null ||
             _hud.State.Repair.IsOpen ||
             _hud.State.Furnace is not null ||
             !this.IsNear(active.TileX, active.TileY)))
        {
            storage.Close();
            active = null;
        }

        _hud.State.Chest = active;
        _shown = active is not null;
        if (active is null)
        {
            this.ResetDrag();
        }
    }

    /// <summary>Handles mouse input for the open chest window once per frame.</summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (_hud.State.Chest is not ChestView chest)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        bool released = _wasDown && !input.LeftMouseDown;
        _wasDown = input.LeftMouseDown;
        ChestTarget target = ChestLayout.HitTest(mouse, width, height, out int index, chest.Capacity);
        if (input.LeftClickPressed)
        {
            if (target == ChestTarget.Close || !ChestLayout.Contains(mouse, width, height, chest.Capacity))
            {
                _hud.State.Chest = null;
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
            _hud.State.ChestDragBagSlot = _dragging ? _pressedBagSlot : -1;
            _hud.State.ChestDragChestSlot = _dragging ? _pressedChestSlot : -1;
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

    private void PutIntoChest(ChestView chest, int bagSlot, byte targetChestSlot)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        if (targetChestSlot == byte.MaxValue && !this.HasAutoRoom(chest, in item))
        {
            _hud.PushNotification(GameText.Get("chest.error.full"), NoticeTone.Warning);
            return;
        }

        _ = _session.Storage.TryPut(targetChestSlot, (ushort)bagSlot, 0, (ushort)item.ItemId);
    }

    private void TakeFromChest(ChestView chest, int chestSlot, ushort targetBagSlot)
    {
        if ((uint)chestSlot >= (uint)chest.Slots.Length || chest.Slots[chestSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = chest.Slots[chestSlot];
        _ = _session.Storage.TryTake((byte)chestSlot, targetBagSlot, 0, (ushort)item.ItemId);
    }

    private bool HasAutoRoom(ChestView chest, in ItemSlot incoming)
    {
        int maxStack = _session.Items.Rules.GetMaxStackSize(incoming.ItemId);
        for (int i = 0; i < chest.Slots.Length; i++)
        {
            ItemSlot slot = chest.Slots[i];
            if (slot.IsEmpty)
            {
                return true;
            }

            if (incoming.IsStackable && slot.IsStackable && slot.ItemId == incoming.ItemId && slot.Quantity < maxStack)
            {
                return true;
            }
        }

        return false;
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
        _hud.State.ChestDragBagSlot = -1;
        _hud.State.ChestDragChestSlot = -1;
    }

    private bool IsNear(int tileX, int tileY)
    {
        float tile = _session.ChunkWorld.TileSize;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        float reach = StationReach.StructureTiles + CloseSlackTiles;
        return MathF.Abs((me.X / tile) - (tileX + 0.5f)) <= reach &&
               MathF.Abs((me.Y / tile) - (tileY + 0.5f)) <= reach &&
               StationReach.CanReachTile(_session.ChunkWorld.Buildings, me, tile, tileX, tileY, (int)MathF.Ceiling(reach));
    }
}
