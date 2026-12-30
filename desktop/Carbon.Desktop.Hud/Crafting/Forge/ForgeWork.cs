// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// The work in hand on the anvil: from the press until the outcome has played, the window shows the piece it started with,
/// so that the answer is not told before the last blow. It keeps a broken piece's name until another is chosen. It draws
/// nothing.
/// </summary>
internal sealed class ForgeWork
{
    private bool _destroyed;
    private bool _passed;

    /// <summary>Gets whether a piece is being worked on.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Gets the slot of the piece in work.</summary>
    public int Slot { get; private set; } = -1;

    /// <summary>Gets the piece as it was at the press.</summary>
    public ItemSlot Piece { get; private set; }

    /// <summary>Gets the protection scroll the attempt spends, or 0.</summary>
    public uint ProtectionItemId { get; private set; }

    /// <summary>Gets the piece that broke and is shown by name until another is chosen; empty when none.</summary>
    public ItemSlot Broken { get; private set; }

    public void Begin(int slot, in ItemSlot piece, uint protectionItemId)
    {
        this.IsHeld = true;
        this.Slot = slot;
        this.Piece = piece;
        this.ProtectionItemId = protectionItemId;
        this.Broken = ItemSlot.Empty;
        _destroyed = false;
        _passed = false;
    }

    /// <summary>Follows the hammer: the work is over when it stops, after the outcome or when no answer came.</summary>
    /// <param name="working">Whether the hammer still works or the outcome still plays.</param>
    /// <param name="outcome">The outcome playing, or none.</param>
    public void Follow(bool working, EnhancementOutcome outcome)
    {
        if (!this.IsHeld)
        {
            return;
        }

        _destroyed |= outcome == EnhancementOutcome.Destroyed;
        if (working)
        {
            return;
        }

        this.IsHeld = false;
        this.Broken = _destroyed && !_passed ? this.Piece : ItemSlot.Empty;
    }

    /// <summary>Shows the piece in work as it was.</summary>
    public void Overlay(Span<ItemSlot> slots)
    {
        if (this.IsHeld && this.Slot >= 0 && this.Slot < slots.Length)
        {
            slots[this.Slot] = this.Piece;
        }
    }

    /// <summary>The player chose the piece in <paramref name="slot"/>: another than the broken one, now or once the work ends, takes its place.</summary>
    public void Chosen(int slot)
    {
        _passed = this.IsHeld && slot != this.Slot;
        this.Broken = ItemSlot.Empty;
    }

    /// <summary>The window is closed: a broken piece is told no more. Work in hand goes on.</summary>
    public void Forget() => this.Broken = ItemSlot.Empty;
}
