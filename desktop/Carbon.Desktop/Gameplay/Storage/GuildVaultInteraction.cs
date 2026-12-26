// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Input;
using Carbon.Desktop.Ui.Controls;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// Scene-side controller of the guild vault window (ADR-085), like the chest window: mirrors the pushed
/// vault into the HUD, closes on another window or on walking away, and turns clicks and drags into requests.
/// </summary>
internal sealed class GuildVaultInteraction(IWorldSession session, HudOverlayRenderer hud, TimeProvider? time = null)
{
    private const float DragThreshold = 6f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly AskFirst<(int Button, long Gold)> _donate = new();
    private int _pressedBagSlot = -1;
    private int _pressedVaultSlot = -1;
    private Vector2 _pressedAt;
    private bool _dragging;
    private bool _wasDown;
    private bool _shown;

    private GuildVaultViewState View => _hud.GuildVaultWindow.View;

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
            ((_shown && _hud.GuildVaultWindow.Content is null) ||
             _hud.PlayerWindow.IsOpen ||
             _hud.ForgeWindow.IsOpen ||
             _hud.TradeWindow.Content is not null ||
             _hud.RepairWindow.IsOpen ||
             _hud.FurnaceWindow.Content is not null ||
             _hud.ChestWindow.Content is not null ||
             !this.IsNear()))
        {
            vault.Close();
            active = null;
        }

        // Only a window this session opened is put away here: a capture shows sample contents the server never sent.
        if (active is null && !_shown)
        {
            return;
        }

        _hud.GuildVaultWindow.Show(active);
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
        if (_hud.GuildVaultWindow.Content is not GuildVaultContents vault)
        {
            return;
        }

        CanvasPointer canvas = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        Vector2 mouse = canvas.Mouse;
        GuildVaultLayout layout = GuildVaultLayout.For(canvas.Width, canvas.Height);
        if (this.View.ShowLog && this.ScrollLog(vault, input, mouse, layout))
        {
            return;
        }

        bool released = _wasDown && !input.LeftMouseDown;
        _wasDown = input.LeftMouseDown;
        GuildVaultTarget target = layout.HitTest(mouse, this.View.ShowLog, this.View.ConfirmDonate, out int index);
        // Right click on a bag stack puts one unit in the vault, with Shift half of it; taking out stays whole (ADR-085 D3).
        if (input.RightClickPressed)
        {
            this.ResetPress();
            if (target == GuildVaultTarget.BagSlot && BagSlots.Read(_session, index) is { IsEmpty: false } stack)
            {
                int quantity = input.ShiftHeld ? Math.Min(ushort.MaxValue, (stack.Quantity + 1) / 2) : 1;
                _ = _session.Social.Vault.TryDeposit(byte.MaxValue, (ushort)index, (ushort)stack.ItemId, (ushort)quantity);
            }

            return;
        }

        if (input.LeftClickPressed)
        {
            this.Press(vault, target, index, mouse, layout);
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

    private void Press(GuildVaultContents vault, GuildVaultTarget target, int index, Vector2 mouse, GuildVaultLayout layout)
    {
        int confirming = this.View.ConfirmDonate;
        this.View.ConfirmDonate = -1;
        if (target == GuildVaultTarget.Close || !layout.Window.Contains(mouse))
        {
            _hud.GuildVaultWindow.Show(null);
            this.ResetPress();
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

            if (_donate.Press((index, gold), _time.GetElapsedTime(0).TotalSeconds))
            {
                _ = _session.Social.Vault.TryDonate(gold);
            }
            else
            {
                this.View.ConfirmDonate = index;
            }
        }
        else if (target == GuildVaultTarget.BagSlot && !BagSlots.Read(_session, index).IsEmpty)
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
    private bool ScrollLog(GuildVaultContents vault, DesktopInputFrame input, Vector2 mouse, GuildVaultLayout layout)
    {
        ScrollRange range = this.View.LogRange;
        range.Resize(vault.Log.Count, GuildVaultLayout.LogRows);
        _ = range.MoveTo(this.View.LogScroll);
        _ = range.Step(Math.Sign(input.ScrollSlotDelta) * 3);
        bool taken = this.View.LogBar.HandlePointer(layout.LogTrack, range, mouse, input.LeftClickPressed, input.LeftMouseDown);
        this.View.LogScroll = range.First;
        return taken;
    }

    private void Release(GuildVaultContents vault, GuildVaultTarget target, int index)
    {
        int fromBag = _pressedBagSlot;
        int fromVault = _pressedVaultSlot;
        bool dragged = _dragging;
        this.ResetPress();

        // A click moves the stack to the other side; a drag also picks the slot it lands in.
        if (fromBag >= 0 && BagSlots.Read(_session, fromBag) is { IsEmpty: false } held)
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

        return StationWindowReach.IsWithin(_session, tileX, tileY);
    }
}
