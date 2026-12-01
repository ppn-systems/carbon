// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Voices;

/// <summary>
/// Fixed-capacity voice slots with priority eviction (ADR-057). When a cue is at its instance cap its oldest voice is
/// reused; when the pool is full the lowest-priority (then oldest) voice is stolen, but never for a quieter priority.
/// Allocation-free after construction.
/// </summary>
public sealed class VoicePool
{
    private readonly Slot[] _slots;
    private long _sequence;

    /// <summary>Initializes a new instance of the <see cref="VoicePool"/> class.</summary>
    /// <param name="capacity">Number of voices (at least 1).</param>
    public VoicePool(int capacity) => _slots = new Slot[Math.Max(1, capacity)];

    /// <summary>Gets the number of voices.</summary>
    public int Capacity => _slots.Length;

    /// <summary>Gets the number of voices in use.</summary>
    public int ActiveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Counts active voices playing cue <paramref name="cueIndex"/>.</summary>
    /// <param name="cueIndex">Cue index.</param>
    /// <returns>Active voice count.</returns>
    public int CountOf(int cueIndex)
    {
        int count = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].Active && _slots[i].CueIndex == cueIndex)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Claims a voice for a cue.</summary>
    /// <param name="cueIndex">Cue index.</param>
    /// <param name="priority">Cue priority (higher wins).</param>
    /// <param name="maxInstances">Instance cap of the cue.</param>
    /// <param name="evicted"><see langword="true"/> when the returned slot was playing and must be stopped first.</param>
    /// <returns>The slot, or <c>-1</c> when every voice outranks <paramref name="priority"/>.</returns>
    public int Acquire(int cueIndex, int priority, int maxInstances, out bool evicted)
    {
        evicted = false;
        int slot = -1;
        if (this.CountOf(cueIndex) >= Math.Max(1, maxInstances))
        {
            slot = this.OldestOf(cueIndex);
            evicted = true;
        }
        else
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    slot = i;
                    break;
                }
            }

            if (slot < 0)
            {
                int victim = this.WeakestVoice();
                if (_slots[victim].Priority > priority)
                {
                    return -1;
                }

                slot = victim;
                evicted = true;
            }
        }

        ref Slot s = ref _slots[slot];
        s.Active = true;
        s.CueIndex = cueIndex;
        s.Priority = priority;
        s.Sequence = ++_sequence;
        s.Generation++;
        return slot;
    }

    /// <summary>Frees a slot.</summary>
    /// <param name="slot">Slot index.</param>
    public void Release(int slot)
    {
        if ((uint)slot < (uint)_slots.Length)
        {
            _slots[slot].Active = false;
        }
    }

    /// <summary>Gets whether a slot is in use.</summary>
    /// <param name="slot">Slot index.</param>
    /// <returns><see langword="true"/> when active.</returns>
    public bool IsActive(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Active;

    /// <summary>Gets the cue index of a slot.</summary>
    /// <param name="slot">Slot index.</param>
    /// <returns>Cue index.</returns>
    public int CueAt(int slot) => _slots[slot].CueIndex;

    /// <summary>Gets the generation of a slot (bumped on every acquire, so stale handles are detected).</summary>
    /// <param name="slot">Slot index.</param>
    /// <returns>Generation.</returns>
    public int GenerationAt(int slot) => _slots[slot].Generation;

    private int OldestOf(int cueIndex)
    {
        int best = -1;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].Active && _slots[i].CueIndex == cueIndex && (best < 0 || _slots[i].Sequence < _slots[best].Sequence))
            {
                best = i;
            }
        }

        return best;
    }

    private int WeakestVoice()
    {
        int best = 0;
        for (int i = 1; i < _slots.Length; i++)
        {
            ref Slot s = ref _slots[i];
            ref Slot b = ref _slots[best];
            if (s.Priority < b.Priority || (s.Priority == b.Priority && s.Sequence < b.Sequence))
            {
                best = i;
            }
        }

        return best;
    }

    private struct Slot
    {
        public bool Active;
        public int CueIndex;
        public int Priority;
        public long Sequence;
        public int Generation;
    }
}
