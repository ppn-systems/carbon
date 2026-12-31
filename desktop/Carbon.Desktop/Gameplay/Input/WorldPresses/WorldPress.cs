// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>The facts of one frame of world input, given to every <see cref="IPressHandler"/>.</summary>
/// <param name="Input">This frame's input.</param>
/// <param name="Cursor">The cursor in world units.</param>
/// <param name="TileX">The column of the tile under the cursor.</param>
/// <param name="TileY">The row of the tile under the cursor.</param>
/// <param name="Width">Viewport width.</param>
/// <param name="Height">Viewport height.</param>
/// <param name="HudShown">Whether the HUD is drawn; what is not drawn takes no press.</param>
internal readonly record struct WorldPress(DesktopInputFrame Input, Vector2 Cursor, int TileX, int TileY, int Width, int Height, bool HudShown);
