// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Smelting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Gameplay.Smelting;

/// <summary>
/// The scene's side of a furnace (ADR-053): mirrors the server's furnace into the HUD, closes the window when the HUD
/// closed it or the player walked away, and turns the mouse into transfers with the same press / drag / release rules as
/// the trade window: a click on a bag item loads it into the slot it belongs in (ore on top, fuel below), a drag drops it
/// on the slot it is released over, and a click on a furnace slot takes it back into the bag. A transfer the furnace
/// cannot make (wrong item, the slot holds another item or is full, no bag room) is refused here with a toast that says
/// why, before anything is sent; the server checks every transfer again.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the window.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_OPEN_FURNACE</c>).</param>
internal sealed class FurnaceInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
{
    /// <summary>UI: the cursor must travel this far (pixels) with the button held before a press becomes a drag.</summary>
    private const float DragThreshold = 6f;

    /// <summary>UI: tiles beyond the server's station reach at which an open furnace window closes (hysteresis).</summary>
    private const float CloseSlackTiles = 0.5f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private int _pressedSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;
    private bool _shown;

    /// <summary>Gets whether a screenshot should wait for the furnace window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) => _options.OpenFurnace && _session.Smelting.Active is null && frame < 150;

    /// <summary>Mirrors the server's furnace into the HUD once a frame and closes the window when it should close.</summary>
    /// <param name="frame">Frame counter (the screenshot tool opens the nearest furnace).</param>
    public void Sync(int frame)
    {
        IFurnaceSession smelting = _session.Smelting;
        FurnaceView? active = smelting.Active;
        if (active is not null &&
            ((_shown && _hud.State.Furnace is null) || _hud.State.ShowPlayerModal || _hud.State.ShowForgeModal ||
             _hud.State.Trader is not null || _hud.State.Repair.IsOpen || _hud.State.Chest is not null || !this.IsNear(active.TileX, active.TileY)))
        {
            smelting.Close();
            active = null;
        }

        _hud.State.Furnace = active;
        _shown = active is not null;
        if (active is null)
        {
            _pressedSlot = -1;
            _dragging = false;
            _hud.State.FurnaceDragSlot = -1;
        }

        if (_options.OpenFurnace && active is null && frame >= 6 && frame % 10 == 6 && this.TryFindNearestFurnace(out int x, out int y))
        {
            _ = smelting.TryOpen(x, y);
        }
    }

    /// <summary>Handles the mouse in the open window, once a frame.</summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (_hud.State.Furnace is not FurnaceView furnace)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        bool released = _wasDown && !input.LeftMouseDown;
        _wasDown = input.LeftMouseDown;
        FurnaceTarget target = FurnaceLayout.HitTest(mouse, width, height, out int bagIndex);
        if (input.LeftClickPressed)
        {
            if (target == FurnaceTarget.Close || !FurnaceLayout.Contains(mouse, width, height))
            {
                _hud.State.Furnace = null;
                return;
            }

            this.OnPress(target, bagIndex, mouse, furnace);
            return;
        }

        if (_pressedSlot < 0)
        {
            return;
        }

        if (input.LeftMouseDown)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            _hud.State.FurnaceDragSlot = _dragging ? _pressedSlot : -1;
            return;
        }

        if (released)
        {
            int slot = _pressedSlot;
            bool dragged = _dragging;
            _pressedSlot = -1;
            _dragging = false;
            _hud.State.FurnaceDragSlot = -1;
            if (!dragged && target == FurnaceTarget.Bag && bagIndex == slot)
            {
                this.Load(slot, null);
            }
            else if (dragged && target is FurnaceTarget.Input or FurnaceTarget.Fuel)
            {
                this.Load(slot, target == FurnaceTarget.Input ? FurnaceSlot.Input : FurnaceSlot.Fuel);
            }
        }
    }

    private void OnPress(FurnaceTarget target, int bagIndex, Vector2 mouse, FurnaceView furnace)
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
                this.Take(FurnaceSlot.Input, furnace.InputItemId);
                return;
            case FurnaceTarget.Fuel when furnace.FuelCount > 0:
                this.Take(FurnaceSlot.Fuel, furnace.FuelItemId);
                return;
            case FurnaceTarget.Output when furnace.OutputCount > 0:
                this.Take(FurnaceSlot.Output, furnace.OutputItemId);
                return;
            case FurnaceTarget.None or FurnaceTarget.Close or FurnaceTarget.Input or FurnaceTarget.Fuel or FurnaceTarget.Output:
            default:
                return;
        }
    }

    private void Take(FurnaceSlot slot, ushort itemId)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if (TakeRefusal(bag, itemId, _session.Items.GetMaxStackSize(itemId)) is string refusal)
        {
            _hud.PushNotification(GameText.Get(refusal), NoticeTone.Warning);
            return;
        }

        _ = _session.Smelting.TryTake(slot, itemId);
    }

    /// <summary>Gets why the bag cannot take <paramref name="itemId"/> back (a text key); <see langword="null"/> when it can.</summary>
    internal static string? TakeRefusal(ReadOnlySpan<ItemSlot> bag, ushort itemId, int maxStack)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < bag.Length; i++)
        {
            if (bag[i].IsEmpty || (bag[i].ItemId == itemId && bag[i].IsStackable && bag[i].Quantity < maxStack))
            {
                return null;
            }
        }

        return "refusal.bag_full";
    }

    /// <summary>Gets why a furnace slot cannot take <paramref name="itemId"/> (a text key); <see langword="null"/> when it can.</summary>
    internal static string? PutRefusal(FurnaceView furnace, FurnaceSlot slot, ushort itemId, int maxStack)
    {
        (ushort heldId, ushort heldCount) = slot == FurnaceSlot.Input
            ? (furnace.InputItemId, furnace.InputCount)
            : (furnace.FuelItemId, furnace.FuelCount);
        if (heldCount == 0)
        {
            return null;
        }

        return heldId != itemId ? "furnace.error.slot_taken"
            : heldCount >= maxStack ? "furnace.error.slot_full"
            : null;
    }

    // Loads a bag stack: into the slot it was dropped on, or (a click) the slot it belongs in.
    private void Load(int bagSlot, FurnaceSlot? dropped)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        ItemSlot item = bag[bagSlot];
        SmeltingTable table = _session.Items.Rules.RecipeCatalog.Smelting;
        bool smeltable = table.TryGetByInput(item.ItemId, out _);
        bool fuel = table.AcceptsAsFuel(item.ItemId);
        FurnaceSlot? slot;
        string refusal;
        if (dropped == FurnaceSlot.Input)
        {
            slot = smeltable ? FurnaceSlot.Input : null;
            refusal = "furnace.error.not_smeltable";
        }
        else if (dropped == FurnaceSlot.Fuel)
        {
            slot = fuel ? FurnaceSlot.Fuel : null;
            refusal = "furnace.error.not_fuel";
        }
        else
        {
            slot = smeltable ? FurnaceSlot.Input : fuel ? FurnaceSlot.Fuel : null;
            refusal = "furnace.error.not_usable";
        }

        if (slot is not FurnaceSlot target)
        {
            _hud.PushNotification(GameText.Get(refusal), NoticeTone.Warning);
            return;
        }

        if (_hud.State.Furnace is FurnaceView furnace &&
            PutRefusal(furnace, target, (ushort)item.ItemId, _session.Items.GetMaxStackSize((ushort)item.ItemId)) is string blocked)
        {
            _hud.PushNotification(GameText.Get(blocked), NoticeTone.Warning);
            return;
        }

        _ = _session.Smelting.TryPut(target, (ushort)bagSlot, 0, (ushort)item.ItemId);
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

    private bool TryFindNearestFurnace(out int x, out int y)
    {
        x = 0;
        y = 0;
        float tile = _session.ChunkWorld.TileSize;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        int ptx = (int)MathF.Floor(me.X / tile);
        int pty = (int)MathF.Floor(me.Y / tile);
        int best = int.MaxValue;
        BuildingGrid buildings = _session.ChunkWorld.Buildings;
        for (int dy = -StationReach.StructureTiles; dy <= StationReach.StructureTiles; dy++)
        {
            for (int dx = -StationReach.StructureTiles; dx <= StationReach.StructureTiles; dx++)
            {
                int wx = ptx + dx;
                int wy = pty + dy;
                int d = (dx * dx) + (dy * dy);
                if (d < best &&
                    buildings.TryGetStructure(wx, wy, out StructureTile st) &&
                    st.Type == StructureKind.Furnace &&
                    !st.IsDestroyed &&
                    StationReach.CanReachTile(buildings, me, tile, wx, wy, StationReach.StructureTiles))
                {
                    best = d;
                    x = wx;
                    y = wy;
                }
            }
        }

        return best != int.MaxValue;
    }
}
