// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// How many attempts one press asks for (ADR-197 D4): the picked chip, kept while the window is open and back to the first
/// when another piece is chosen, and the second press a series that could break the piece takes. It draws nothing.
/// </summary>
internal sealed class AttemptChoice
{
    private static readonly byte[] s_counts = [1, 10, 100];

    private int _slot = -1;
    private uint _itemId;

    /// <summary>Gets the counts the chips offer.</summary>
    public static ReadOnlySpan<byte> Counts => s_counts;

    /// <summary>Gets the picked chip.</summary>
    public int Index { get; private set; }

    /// <summary>Gets how many attempts a press asks for at most.</summary>
    public byte Count => s_counts[this.Index];

    /// <summary>Gets whether the button waits for its second press.</summary>
    public bool IsArmed { get; private set; }

    /// <summary>Follows the chosen piece: another one is pressed once again.</summary>
    public void Follow(int slot, uint itemId)
    {
        if (slot == _slot && itemId == _itemId)
        {
            return;
        }

        (_slot, _itemId) = (slot, itemId);
        this.Reset();
    }

    public void Pick(int index)
    {
        this.Index = index;
        this.IsArmed = false;
    }

    /// <summary>
    /// Takes a press of the button, and says whether it goes: a series on a piece that could break takes a second one.
    /// </summary>
    /// <param name="canBreak">Whether an attempt could destroy the piece.</param>
    public bool Press(bool canBreak)
    {
        if (canBreak && this.Count > 1 && !this.IsArmed)
        {
            this.IsArmed = true;
            return false;
        }

        this.IsArmed = false;
        return true;
    }

    /// <summary>Takes back a first press.</summary>
    public void Disarm() => this.IsArmed = false;

    public void Reset()
    {
        this.Index = 0;
        this.IsArmed = false;
    }
}
