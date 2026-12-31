// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social.Party;

/// <summary>Where the party frame stands in the left column, and how tall its rows are this frame.</summary>
public readonly record struct PartyLayout(float Top, float RowHeight)
{
    /// <summary>The space between two rows.</summary>
    public const float RowGap = 6f;

    /// <summary>From one row to the next with the name, both bars and the realm.</summary>
    public const float FullRow = 49f;

    /// <summary>From one row to the next with the name and health only, when the column would reach the chat box.</summary>
    public const float CompactRow = 30f;

    /// <summary>Gets whether the rows show the name and health only.</summary>
    public bool IsCompact => this.RowHeight < FullRow;
}
