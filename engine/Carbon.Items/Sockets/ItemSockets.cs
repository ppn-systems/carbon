// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sockets;

/// <summary>
/// The gems set in one item (ADR-093 D6): two bytes, one gem per byte, so <see cref="Containers.ItemSlot"/> stays
/// unmanaged and the same 16 bits travel on the wire and in saves. A byte is a gem code (<see cref="Gem"/>), or 0 when empty.
/// How many of the two sockets an item really has follows from its tier and is never stored.
/// </summary>
/// <param name="Packed">Socket 0 in the low byte, socket 1 in the high byte.</param>
public readonly record struct ItemSockets(ushort Packed)
{
    /// <summary>The most sockets an item can ever have.</summary>
    public const int Capacity = 2;

    /// <summary>Gets a value indicating whether no socket holds a gem.</summary>
    public bool IsEmpty => this.Packed == 0;

    /// <summary>Gets the gem in socket <paramref name="index"/> (empty past the last socket).</summary>
    /// <param name="index">Socket index.</param>
    public Gem this[int index] => (uint)index < Capacity ? new Gem((byte)(this.Packed >> (index * 8))) : default;

    /// <summary>Returns these sockets with <paramref name="gem"/> in socket <paramref name="index"/>.</summary>
    /// <param name="index">Socket index; an index past the last socket changes nothing.</param>
    /// <param name="gem">Gem, or <c>default</c> to empty the socket.</param>
    /// <returns>The changed sockets.</returns>
    public ItemSockets With(int index, Gem gem) => (uint)index < Capacity
        ? new ItemSockets((ushort)((this.Packed & ~(0xFF << (index * 8))) | (gem.Code << (index * 8))))
        : this;
}
