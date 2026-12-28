// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Storage;

/// <summary>
/// What one placed storage chest holds (ADR-072): 27 item slots persisted with the chunk the chest stands in
/// (<see cref="Streaming.Changes.ChunkContents.Chests"/>) and never replicated inside chunk packets.
/// </summary>
public sealed class ChestState
{
    /// <summary>Fixed number of item slots inside one chest.</summary>
    public const int SlotCount = 27;

    /// <summary>Combined number of item slots inside a paired double chest.</summary>
    public const int DoubleSlotCount = SlotCount * 2;

    private readonly StoredItemSlot[] _slots = new StoredItemSlot[SlotCount];

    /// <summary>
    /// Gets or sets the UTC time in Unix milliseconds the server last filled this chest with loot (ADR-126 D1);
    /// 0 for a chest it never filled. It is saved even while the chest is empty.
    /// </summary>
    public long FilledAtUnixMs { get; set; }

    /// <summary>
    /// Gets or sets the owner ids of those who alone may open the chest (ADR-205 D9); empty for a chest anyone with the
    /// right to it opens.
    /// </summary>
    public ulong[] Openers { get; set; } = [];

    /// <summary>Gets a read-only view of every slot in index order.</summary>
    public ReadOnlySpan<StoredItemSlot> Slots => _slots;

    /// <summary>Gets a value indicating whether every slot is empty.</summary>
    public bool IsEmpty
    {
        get
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Gets a value indicating whether there is nothing to store: no item, and no fill time that a refill waits for
    /// (ADR-126 D1).
    /// </summary>
    public bool IsBlank => this.FilledAtUnixMs == 0L && this.IsEmpty;

    /// <summary>Gets the number of non-empty slots.</summary>
    public int OccupiedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Gets the slot at <paramref name="index"/>.</summary>
    /// <param name="index">Zero-based slot index (<c>0..26</c>).</param>
    /// <returns>The stored item stack, or <see cref="StoredItemSlot.Empty"/>.</returns>
    public StoredItemSlot GetSlot(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _slots.Length);
        return _slots[index];
    }

    /// <summary>Sets the slot at <paramref name="index"/>.</summary>
    /// <param name="index">Zero-based slot index (<c>0..26</c>).</param>
    /// <param name="slot">The new item stack.</param>
    public void SetSlot(int index, in StoredItemSlot slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _slots.Length);
        _slots[index] = slot.IsEmpty ? StoredItemSlot.Empty : slot;
    }

    /// <summary>Creates an independent copy of this chest.</summary>
    public ChestState Clone()
    {
        ChestState copy = new() { FilledAtUnixMs = this.FilledAtUnixMs, Openers = this.Openers };
        Array.Copy(_slots, copy._slots, _slots.Length);
        return copy;
    }
}
