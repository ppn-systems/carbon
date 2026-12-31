// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Ui.Controls.Layout;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The mouse in the guild vault window (ADR-085): clicks and drags become deposits, withdrawals and donations.</summary>
/// <param name="window">The guild vault window.</param>
/// <param name="time">The clock the donation question is asked by.</param>
internal sealed class GuildVaultGestures(GuildVaultWindow window, TimeProvider time)
{
    private const float DragThreshold = 6f;

    private readonly AskFirst<(int Button, long Gold)> _donate = new();
    private int _pressedBagSlot = -1;
    private int _pressedVaultSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;

    private GuildVaultViewState View => window.View;

    public void Handle(IWorldInventoryView inventory, ISocialSession social, GuildVaultContents vault, in HudWindowInput input)
    {
        Vector2 mouse = input.Mouse;
        GuildVaultLayout layout = GuildVaultLayout.For(input.ViewportWidth, input.ViewportHeight);
        if (this.View.ShowLog && this.ScrollLog(vault, in input, mouse, layout))
        {
            return;
        }

        bool released = _wasDown && !input.LeftHeld;
        _wasDown = input.LeftHeld;
        GuildVaultTarget target = layout.HitTest(mouse, this.View.ShowLog, this.View.ConfirmDonate, out int index);
        // Right click on a bag stack puts one unit in the vault, with Shift half of it; taking out stays whole (ADR-085 D3).
        if (input.RightPressed)
        {
            this.Reset();
            if (target == GuildVaultTarget.BagSlot && BagSlots.Read(inventory, index) is { IsEmpty: false } stack)
            {
                int quantity = input.Shift ? Math.Min(ushort.MaxValue, (stack.Quantity + 1) / 2) : 1;
                _ = social.Vault.TryDeposit(DepositInGuildVault.AnyVaultSlot, (ushort)index, (ushort)stack.ItemId, (ushort)quantity);
            }

            return;
        }

        if (input.LeftPressed)
        {
            this.Press(inventory, social, vault, target, index, mouse, layout);
            return;
        }

        if (_pressedBagSlot < 0 && _pressedVaultSlot < 0)
        {
            return;
        }

        if (input.LeftHeld)
        {
            _dragging |= Vector2.DistanceSquared(mouse, _pressedAt) > DragThreshold * DragThreshold;
            this.View.DragBagSlot = _dragging ? _pressedBagSlot : -1;
            this.View.DragVaultSlot = _dragging ? _pressedVaultSlot : -1;
            return;
        }

        if (released)
        {
            this.Release(inventory, social, vault, target, index);
        }
    }

    private void Press(IWorldInventoryView inventory, ISocialSession social, GuildVaultContents vault, GuildVaultTarget target, int index,
        Vector2 mouse, GuildVaultLayout layout)
    {
        int confirming = this.View.ConfirmDonate;
        this.View.ConfirmDonate = -1;
        if (target == GuildVaultTarget.Close || !layout.Window.Contains(mouse))
        {
            window.Show(null);
            this.Reset();
            return;
        }

        if (target == GuildVaultTarget.Cancel)
        {
            _donate.Reset();
        }
        else if (target == GuildVaultTarget.Tab)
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

            // Donated gold is gone for good: the first click asks, the second sends what was asked.
            if (confirming != index)
            {
                _donate.Reset();
            }

            if (_donate.Press((index, gold), time.GetElapsedTime(0).TotalSeconds))
            {
                _ = social.Vault.TryDonate(gold);
            }
            else
            {
                this.View.ConfirmDonate = index;
            }
        }
        else if (target == GuildVaultTarget.BagSlot && !BagSlots.Read(inventory, index).IsEmpty)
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

    // The wheel moves the log three lines; its scroll bar pages or drags and keeps the pointer while it does.
    private bool ScrollLog(GuildVaultContents vault, in HudWindowInput input, Vector2 mouse, GuildVaultLayout layout)
    {
        ScrollRange range = this.View.LogRange;
        range.Resize(vault.Log.Count, GuildVaultLayout.LogRows);
        _ = range.MoveTo(this.View.LogScroll);
        _ = range.Step(Math.Sign(input.Wheel) * 3);
        bool taken = this.View.LogBar.HandlePointer(layout.LogTrack, range, mouse, input.LeftPressed, input.LeftHeld);
        this.View.LogScroll = range.First;
        return taken;
    }

    private void Release(IWorldInventoryView inventory, ISocialSession social, GuildVaultContents vault, GuildVaultTarget target, int index)
    {
        int fromBag = _pressedBagSlot;
        int fromVault = _pressedVaultSlot;
        bool dragged = _dragging;
        this.Reset();

        // A click moves the stack to the other side; a drag also picks the slot it lands in.
        if (fromBag >= 0 && BagSlots.Read(inventory, fromBag) is { IsEmpty: false } held)
        {
            if (!dragged && target == GuildVaultTarget.BagSlot && index == fromBag)
            {
                _ = social.Vault.TryDeposit(DepositInGuildVault.AnyVaultSlot, (ushort)fromBag, (ushort)held.ItemId);
            }
            else if (dragged && target == GuildVaultTarget.VaultSlot && index < vault.SlotCount)
            {
                _ = social.Vault.TryDeposit((byte)index, (ushort)fromBag, (ushort)held.ItemId);
            }
        }
        else if (fromVault >= 0 && !vault.Slots[fromVault].IsEmpty)
        {
            ushort itemId = (ushort)vault.Slots[fromVault].ItemId;
            if (!dragged && target == GuildVaultTarget.VaultSlot && index == fromVault)
            {
                _ = social.Vault.TryWithdraw((byte)fromVault, WithdrawFromGuildVault.AnyBagSlot, itemId);
            }
            else if (dragged && target == GuildVaultTarget.BagSlot)
            {
                _ = social.Vault.TryWithdraw((byte)fromVault, (ushort)index, itemId);
            }
        }
    }

    public void Reset()
    {
        _pressedBagSlot = -1;
        _pressedVaultSlot = -1;
        _dragging = false;
        this.View.DragBagSlot = -1;
        this.View.DragVaultSlot = -1;
    }
}
