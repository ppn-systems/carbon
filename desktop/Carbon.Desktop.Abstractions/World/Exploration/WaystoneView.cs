// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>The last waystone list the server sent (ADR-126).</summary>
/// <param name="Serial">Grows with every answer, so a window knows when to start over.</param>
/// <param name="Status">Whether the last command succeeded.</param>
/// <param name="TileX">Tile X of the waystone used.</param>
/// <param name="TileY">Tile Y of the waystone used.</param>
/// <param name="Entries">The destinations in the order shown; <see langword="null"/> before the first answer.</param>
public readonly record struct WaystoneView(uint Serial, OpStatus Status, int TileX, int TileY, WaystoneDestinationView[]? Entries);
