// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Audio;

/// <summary>
/// Remembers who is in sight, look by look: here since the last one, just come, or gone. Whoever left stays remembered
/// until the room is needed, the one seen longest ago first. When the room is full of those in sight, who is not
/// remembered stays so. Allocation-free after construction.
/// </summary>
internal sealed class SightMemory(int capacity)
{
    private readonly ulong[] _ids = new ulong[capacity];
    private readonly uint[] _seen = new uint[capacity];
    private uint _look;

    /// <summary>Gets how many can be remembered.</summary>
    public int Capacity => _ids.Length;

    /// <summary>Gets whether this is the first look since everybody was forgotten.</summary>
    public bool IsFirstLook => _look == 1;

    /// <summary>Starts a look.</summary>
    public void Look() => _look++;

    /// <summary>Takes one who is in sight at this look.</summary>
    public Sighting See(ulong networkId)
    {
        int slot = this.Find(networkId);
        if (slot >= 0)
        {
            bool here = _look > 1 && _seen[slot] >= _look - 1;
            _seen[slot] = _look;
            return new Sighting(slot, here, Known: true);
        }

        slot = networkId == 0 ? -1 : this.Stalest();
        if (slot >= 0)
        {
            _ids[slot] = networkId;
            _seen[slot] = _look;
        }

        return new Sighting(slot, Here: false, Known: false);
    }

    /// <summary>Gets the slot of one who is remembered, in sight or not, or -1.</summary>
    public int Find(ulong networkId) => networkId == 0 ? -1 : Array.IndexOf(_ids, networkId);

    /// <summary>Gets whether the one in <paramref name="slot"/> was in sight at the look before and is not at this one.</summary>
    public bool IsGone(int slot) => _ids[slot] != 0 && _seen[slot] == _look - 1;

    /// <summary>Forgets everybody.</summary>
    public void Forget()
    {
        Array.Clear(_ids);
        Array.Clear(_seen);
        _look = 0;
    }

    // Never one seen at this look or the last: its owner may still have to say that it left.
    private int Stalest()
    {
        int stalest = -1;
        for (int i = 0; i < _ids.Length; i++)
        {
            if (_ids[i] == 0)
            {
                return i;
            }

            if (_seen[i] + 1 < _look && (stalest < 0 || _seen[i] < _seen[stalest]))
            {
                stalest = i;
            }
        }

        return stalest;
    }
}
