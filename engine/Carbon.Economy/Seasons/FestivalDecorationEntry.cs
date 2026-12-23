// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Seasons;

/// <summary>A decoration drawn in Skyhaven during an event. It is never part of the map.</summary>
public sealed class FestivalDecorationEntry
{
    /// <summary>Gets or sets the <c>StructureKind</c> value whose art is drawn.</summary>
    public byte StructureType { get; set; }

    /// <summary>Gets or sets the tile X.</summary>
    public int X { get; set; }

    /// <summary>Gets or sets the tile Y.</summary>
    public int Y { get; set; }
}
