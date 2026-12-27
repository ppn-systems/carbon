// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Caverns.Kinds;

/// <summary>How often a kind lays one trap, in the first land.</summary>
internal sealed class MineRowTrapDocument
{
    public string? Prop { get; init; }

    public float Chance { get; init; }
}
