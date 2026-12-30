// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Containers;

/// <summary>
/// The sockets of one item (ADR-093 D6, ADR-197 D5): two bytes, one per socket, so <see cref="Containers.ItemSlot"/> stays
/// unmanaged and the same 16 bits travel on the wire and in saves. A byte is 0 for a socket not drilled,
/// <see cref="OpenCode"/> for one drilled and empty, else the gem code (<see cref="Gem"/>). Sockets are drilled in order.
/// How many an item can have follows from its tier and is never stored.
/// </summary>
/// <param name="Packed">Socket 0 in the low byte, socket 1 in the high byte.</param>
public readonly record struct ItemSockets(ushort Packed)
{
    /// <summary>The most sockets an item can ever have.</summary>
    public const int Capacity = 2;

    /// <summary>The byte of a socket that is drilled and holds no gem.</summary>
    public const byte OpenCode = byte.MaxValue;

    /// <summary>Gets a value indicating whether no socket has been drilled, so the item is as it was made.</summary>
    public bool IsEmpty => this.Packed == 0;

    /// <summary>Gets how many sockets are drilled.</summary>
    public int Drilled
    {
        get
        {
            int drilled = 0;
            while (drilled < Capacity && this.IsDrilled(drilled))
            {
                drilled++;
            }

            return drilled;
        }
    }

    /// <summary>Gets the gem in socket <paramref name="index"/>; none for a socket that is open, not drilled or past the last.</summary>
    /// <param name="index">Socket index.</param>
    public Gem this[int index]
    {
        get
        {
            byte code = this.CodeAt(index);
            return code == OpenCode ? default : new Gem(code);
        }
    }

    /// <summary>Gets whether socket <paramref name="index"/> is drilled, with or without a gem.</summary>
    /// <param name="index">Socket index.</param>
    public bool IsDrilled(int index) => this.CodeAt(index) != 0;

    /// <summary>Returns these sockets with the next one drilled and empty; all drilled changes nothing.</summary>
    public ItemSockets DrillNext()
    {
        int next = this.Drilled;
        return next < Capacity ? this.Write(next, OpenCode) : this;
    }

    /// <summary>
    /// Returns these sockets with <paramref name="gem"/> in socket <paramref name="index"/>, which is then drilled. Taking a
    /// gem out of a socket not drilled changes nothing: only <see cref="DrillNext"/> opens one.
    /// </summary>
    /// <param name="index">Socket index; an index past the last socket changes nothing.</param>
    /// <param name="gem">Gem, or <c>default</c> to leave the socket open and empty.</param>
    /// <returns>The changed sockets.</returns>
    public ItemSockets With(int index, Gem gem) =>
        (uint)index < Capacity && (gem.IsValid || this.IsDrilled(index))
            ? this.Write(index, gem.IsValid ? gem.Code : OpenCode)
            : this;

    private byte CodeAt(int index) => (uint)index < Capacity ? (byte)(this.Packed >> (index * 8)) : (byte)0;

    private ItemSockets Write(int index, byte code) =>
        new((ushort)((this.Packed & ~(0xFF << (index * 8))) | (code << (index * 8))));
}
