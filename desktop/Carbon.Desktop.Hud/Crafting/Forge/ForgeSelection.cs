// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// The piece the forge works on: the one the player picked, or the one this opening of the window suggested, while it is
/// still in its slot. Once it is gone nothing is chosen until the player picks again.
/// </summary>
internal sealed class ForgeSelection
{
    private readonly Action<int> _shown;
    private readonly ForgeWork _work;
    private int _slot = -1;
    private ItemIdentity _item;
    private int _twins;
    private bool _picked;

    // True until this opening has suggested an item: a lost item is never replaced by another.
    private bool _maySuggest = true;

    /// <param name="shown">Told the slot whenever another piece, or none (<c>-1</c>), comes to be shown.</param>
    /// <param name="work">The piece in work, which stays chosen: the next press must not spend on one nobody chose.</param>
    public ForgeSelection(Action<int> shown, ForgeWork work)
    {
        _shown = shown;
        _work = work;
    }

    public void Pick(int slot, ReadOnlySpan<ItemSlot> slots)
    {
        this.Choose(slot, slots);
        _picked = true;
    }

    /// <summary>Forgets the chosen item: the window is closed, and its next opening may suggest one again.</summary>
    public void Forget()
    {
        if (_work.IsHeld)
        {
            return;
        }

        _slot = -1;
        _picked = false;
        _maySuggest = true;
        _shown(-1);
    }

    /// <summary>A suggestion the player never touched is made again for another tab; a pick, or a loss, stands.</summary>
    public void DropSuggestion()
    {
        if (!_picked && _slot >= 0)
        {
            this.Forget();
        }
    }

    /// <summary>Returns the chosen slot among <paramref name="eligible"/>, or <c>-1</c>.</summary>
    /// <param name="slots">What is carried.</param>
    /// <param name="eligible">What the shown tab can work on.</param>
    /// <param name="preferForged">Whether a suggestion takes the most enhanced item (screenshot previews).</param>
    public int Resolve(ReadOnlySpan<ItemSlot> slots, List<ushort> eligible, bool preferForged)
    {
        ArgumentNullException.ThrowIfNull(eligible);
        if (_slot >= 0 && !this.IsStillThere(slots))
        {
            _slot = -1;
            _shown(-1);
        }

        if (_slot < 0 && _maySuggest && eligible.Count > 0)
        {
            int suggested = eligible[0];
            for (int i = 1; preferForged && i < eligible.Count; i++)
            {
                if (slots[eligible[i]].UpgradeLevel > slots[suggested].UpgradeLevel)
                {
                    suggested = eligible[i];
                }
            }

            this.Choose(suggested, slots);
        }

        // An item the current tab cannot work on stays chosen for the tab that can.
        return _slot >= 0 && eligible.Contains((ushort)_slot) ? _slot : -1;
    }

    private void Choose(int slot, ReadOnlySpan<ItemSlot> slots)
    {
        ItemIdentity item = ItemIdentity.Of(in slots[slot]);
        if (slot != _slot || item != _item)
        {
            _shown(slot);
        }

        _slot = slot;
        _item = item;
        _twins = CountTwins(slots, item);
        _maySuggest = false;
    }

    // The item in the slot may change in place (the forge's own work), but another item moved there is not it.
    private bool IsStillThere(ReadOnlySpan<ItemSlot> slots)
    {
        ItemSlot now = slots[_slot];
        if (now.IsEmpty || now.ItemId != _item.ItemId || now.InstanceId != _item.InstanceId)
        {
            return false;
        }

        ItemIdentity identity = ItemIdentity.Of(in now);
        if (identity != _item)
        {
            // Worked in place there is one item fewer like the old one; moved, it is still somewhere.
            if (CountTwins(slots, _item) >= _twins)
            {
                return false;
            }

            _item = identity;
        }

        _twins = CountTwins(slots, _item);
        return true;
    }

    private static int CountTwins(ReadOnlySpan<ItemSlot> slots, ItemIdentity item)
    {
        int count = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && ItemIdentity.Of(in slots[i]) == item)
            {
                count++;
            }
        }

        return count;
    }
}
