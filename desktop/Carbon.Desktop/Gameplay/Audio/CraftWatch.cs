// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>
/// Waits for the goods of a craft that was asked for. The server says no word when a craft is done: the bag holds more of
/// the output than before. A refusal brings nothing, and the wait ends.
/// </summary>
internal sealed class CraftWatch
{
    private const float PatienceSeconds = 3f;

    private uint _item;
    private int _held;
    private float _left;

    /// <summary>Gets the crafts whose goods have arrived.</summary>
    public uint Done { get; private set; }

    /// <summary>Starts to wait for <paramref name="outputItemId"/>, of which <paramref name="bag"/> holds what it did before.</summary>
    public void Await(uint outputItemId, ReadOnlySpan<ItemSlot> bag)
    {
        _item = outputItemId;
        _held = Count(bag, outputItemId);
        _left = PatienceSeconds;
    }

    /// <summary>Looks into the bag of this frame.</summary>
    public void Look(ReadOnlySpan<ItemSlot> bag, float dt)
    {
        if (_left <= 0f)
        {
            return;
        }

        if (Count(bag, _item) > _held)
        {
            this.Done++;
            _left = 0f;
            return;
        }

        _left -= dt;
    }

    private static int Count(ReadOnlySpan<ItemSlot> bag, uint itemId)
    {
        int count = 0;
        for (int i = 0; i < bag.Length; i++)
        {
            count += bag[i].ItemId == itemId ? Math.Max(0, bag[i].Quantity) : 0;
        }

        return count;
    }
}
