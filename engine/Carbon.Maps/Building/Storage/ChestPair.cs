// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Storage;

/// <summary>Resolved single or double chest pairing centered on a requested chest tile.</summary>
/// <param name="PrimaryX">World tile X of the primary half (slots <c>0..26</c>).</param>
/// <param name="PrimaryY">World tile Y of the primary half (slots <c>0..26</c>).</param>
/// <param name="SecondaryX">World tile X of the partner half when <paramref name="IsDouble"/> is true; equals <paramref name="PrimaryX"/> otherwise.</param>
/// <param name="SecondaryY">World tile Y of the partner half when <paramref name="IsDouble"/> is true; equals <paramref name="PrimaryY"/> otherwise.</param>
/// <param name="IsDouble">Whether this tile forms part of a 54-slot double chest.</param>
/// <param name="RequestedHalf">Which half of the pair the queried tile occupies.</param>
public readonly record struct ChestPair(
    int PrimaryX,
    int PrimaryY,
    int SecondaryX,
    int SecondaryY,
    bool IsDouble,
    ChestHalfKind RequestedHalf)
{
    /// <summary>Gets the total slot capacity (27 for single, 54 for double).</summary>
    public int Capacity => this.IsDouble ? ChestState.DoubleSlotCount : ChestState.SlotCount;
}
