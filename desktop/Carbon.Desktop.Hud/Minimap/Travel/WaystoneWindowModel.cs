// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.World.Exploration;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>What the waystone window offers for a list the server sent (ADR-126). Pure, so it can be tested.</summary>
internal static class WaystoneWindowModel
{
    /// <summary>Gets whether the answer belongs to the waystone the window was opened at.</summary>
    public static bool IsFor(in WaystoneView view, (int TileX, int TileY) stone) =>
        view.Entries is not null && view.TileX == stone.TileX && view.TileY == stone.TileY;

    public static int PageCount(int entries) => Math.Max(1, (entries + WaystoneWindowLayout.Rows - 1) / WaystoneWindowLayout.Rows);

    /// <summary>Gets the entry that is the waystone used itself, or -1.</summary>
    public static int Here(in WaystoneView view, string currentWorldId)
    {
        if (view.Entries is not { } entries)
        {
            return -1;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            WaystoneDestinationView entry = entries[i];
            if (entry.Kind == WaystoneDestinationKind.Waystone && entry.TileX == view.TileX && entry.TileY == view.TileY &&
                string.Equals(entry.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets the entry of a row of a page, or -1 when the row is empty.</summary>
    public static int EntryAt(in WaystoneView view, int page, int row)
    {
        int index = (page * WaystoneWindowLayout.Rows) + row;
        return view.Entries is { } entries && row >= 0 && row < WaystoneWindowLayout.Rows && index < entries.Length ? index : -1;
    }
}
