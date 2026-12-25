// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Party;

/// <summary>Where the party frame stands in the left column, and how tall its rows are this frame.</summary>
public readonly record struct PartyLayout(float Top, float RowHeight)
{
    /// <summary>A row with the name, both bars and the realm.</summary>
    public const float FullRow = 40f;

    /// <summary>A row with the name and health only, when the column would reach the chat box.</summary>
    public const float CompactRow = 28f;

    /// <summary>Gets whether the rows show the name and health only.</summary>
    public bool IsCompact => this.RowHeight < FullRow;
}
