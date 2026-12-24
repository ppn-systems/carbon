// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// Scene-side controller of the guild vault window (ADR-085), like <see cref="ChestInteraction"/>: mirrors the pushed
/// vault into the HUD, closes on another window or on walking away, and turns clicks and drags into requests.
/// </summary>
internal sealed class GuildVaultInteraction(IWorldSession session, HudOverlayRenderer hud)
{
    private const float DragThreshold = 6f;
    private const float CloseSlackTiles = 0.5f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private int _pressedBagSlot = -1;
    private int _pressedVaultSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;
    private bool _shown;

    private GuildVaultViewState View => _hud.State.GuildVaultView;

    /// <summary>Once per frame: shows what the server pushed, or closes.</summary>
    public void Sync()
    {
        IGuildVaultSession vault = _session.Social.Vault;
        GuildVaultResult refusal = vault.TryTakeRefusal();
        if (refusal != GuildVaultResult.Ok)
        {
            _hud.PushNotification(GuildVaultText.Refusal(refusal), NoticeTone.Warning);
        }

        GuildVaultContents? active = vault.Active;
        if (active is not null &&
            ((_shown && _hud.State.GuildVault is null) ||
             _hud.State.ShowPlayerModal ||
             _hud.State.ShowForgeModal ||
             _hud.State.Trader is not null ||
             _hud.State.Repair.IsOpen ||
             _hud.State.Furnace is not null ||
             _hud.State.Chest is not null ||
             !this.IsNear()))
        {
            vault.Close();
            active = null;
        }

        _hud.State.GuildVault = active;
        _shown = active is not null;
        if (active is null)
        {
            this.ResetPress();
            this.View.Reset();
        }
    }

    /// <summary>Handles the mouse for the open window once per frame.</summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (_hud.State.GuildVault is not GuildVaultContents vault)
        {
            return;
        }

        if (this.View.ShowLog && input.ScrollSlotDelta != 0)
        {
            int last = Math.Max(0, vault.Log.Count - GuildVaultLayout.LogRows);
            this.View.LogScroll = Math.Clamp(this.View.LogScroll + (Math.Sign(input.ScrollSlotDelta) * 3), 0, last);
        }

        Vector2 mouse = input.MouseScreenPosition;
        bool released = _wasDown && !input.LeftMouseDown;
        _wasDown = input.LeftMouseDown;
        GuildVaultTarget target = GuildVaultLayout.HitTest(mouse, width, height, this.View.ShowLog, out int index);
        // Right click on a bag stack puts one unit in the vault, with Shift half of it; taking out stays whole (ADR-085 D3).
        if (input.RightClickPressed)
        {
            this.ResetPress();
            if (target == GuildVaultTarget.BagSlot && this.BagItem(index) is { IsEmpty: false } stack)
            {
                int quantity = input.ShiftHeld ? Math.Min(ushort.MaxValue, (stack.Quantity + 1) / 2) : 1;
                _ = _session.Social.Vault.TryDeposit(byte.MaxValue, (ushort)index, (ushort)stack.ItemId, (ushort)quantity);
            }

            return;
        }

        if (input.LeftClickPressed)
        {
            this.Press(vault, target, index, mouse, width, height);
            return;
        }

        if (_pressedBagSlot < 0 && _pressedVaultSlot < 0)
        {
            return;
        }

        if (input.LeftMouseDown)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            this.View.DragBagSlot = _dragging ? _pressedBagSlot : -1;
            this.View.DragVaultSlot = _dragging ? _pressedVaultSlot : -1;
            return;
        }

        if (released)
        {
            this.Release(vault, target, index);
        }
    }

    private void Press(GuildVaultContents vault, GuildVaultTarget target, int index, Vector2 mouse, int width, int height)
    {
        int confirming = this.View.ConfirmDonate;
        this.View.ConfirmDonate = -1;
        if (target == GuildVaultTarget.Close || !GuildVaultLayout.Contains(mouse, width, height))
        {
            _hud.State.GuildVault = null;
            this.ResetPress();
            return;
        }

        if (target == GuildVaultTarget.Tab)
        {
            this.View.ShowLog = index == 1;
            this.View.LogScroll = 0;
        }
        else if (target == GuildVaultTarget.Donate)
        {
            long gold = GuildVaultText.DonateAmount(vault, index);
            if (gold <= 0L)
            {
                return;
            }

            // Donated gold is gone for good: the first click asks, the second sends.
            if (confirming == index)
            {
                _ = _session.Social.Vault.TryDonate(gold);
            }
            else
            {
                this.View.ConfirmDonate = index;
            }
        }
        else if (target == GuildVaultTarget.BagSlot && !this.BagItem(index).IsEmpty)
        {
            _pressedBagSlot = index;
            _pressedAt = mouse;
        }
        else if (target == GuildVaultTarget.VaultSlot && !vault.Slots[index].IsEmpty)
        {
            _pressedVaultSlot = index;
            _pressedAt = mouse;
        }
    }

    private void Release(GuildVaultContents vault, GuildVaultTarget target, int index)
    {
        int fromBag = _pressedBagSlot;
        int fromVault = _pressedVaultSlot;
        bool dragged = _dragging;
        this.ResetPress();

        // A click moves the stack to the other side; a drag also picks the slot it lands in.
        if (fromBag >= 0 && this.BagItem(fromBag) is { IsEmpty: false } held)
        {
            if (!dragged && target == GuildVaultTarget.BagSlot && index == fromBag)
            {
                _ = _session.Social.Vault.TryDeposit(byte.MaxValue, (ushort)fromBag, (ushort)held.ItemId);
            }
            else if (dragged && target == GuildVaultTarget.VaultSlot && index < vault.SlotCount)
            {
                _ = _session.Social.Vault.TryDeposit((byte)index, (ushort)fromBag, (ushort)held.ItemId);
            }
        }
        else if (fromVault >= 0 && !vault.Slots[fromVault].IsEmpty)
        {
            ushort itemId = (ushort)vault.Slots[fromVault].ItemId;
            if (!dragged && target == GuildVaultTarget.VaultSlot && index == fromVault)
            {
                _ = _session.Social.Vault.TryWithdraw((byte)fromVault, ushort.MaxValue, itemId);
            }
            else if (dragged && target == GuildVaultTarget.BagSlot)
            {
                _ = _session.Social.Vault.TryWithdraw((byte)fromVault, (ushort)index, itemId);
            }
        }
    }

    private ItemSlot BagItem(int slot)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        return (uint)slot < PlayerInventoryLayout.BagLimit ? bag[slot] : ItemSlot.Empty;
    }

    private void ResetPress()
    {
        _pressedBagSlot = -1;
        _pressedVaultSlot = -1;
        _dragging = false;
        this.View.DragBagSlot = -1;
        this.View.DragVaultSlot = -1;
    }

    private bool IsNear()
    {
        if (!GuildVaultChest.TryGet(_session.WorldId, out int tileX, out int tileY))
        {
            return false;
        }

        float tile = _session.ChunkWorld.TileSize;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        float reach = StationReach.StructureTiles + CloseSlackTiles;
        return MathF.Abs((me.X / tile) - (tileX + 0.5f)) <= reach && MathF.Abs((me.Y / tile) - (tileY + 0.5f)) <= reach;
    }
}
