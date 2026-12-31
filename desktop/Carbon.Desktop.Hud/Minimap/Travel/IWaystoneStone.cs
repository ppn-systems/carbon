// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>What the waystone window's drawing reads of the stone that was used.</summary>
/// <remarks>
/// No move was right: the window that answers opens and closes with the other windows, above the travel that draws it.
/// </remarks>
internal interface IWaystoneStone
{
    /// <summary>Gets the tile of the stone.</summary>
    (int TileX, int TileY) Tile { get; }

    /// <summary>Gets the page of destinations shown.</summary>
    int Page { get; }

    /// <summary>Gets the field the stone's name is typed in.</summary>
    TextFieldBuffer Name { get; }
}
