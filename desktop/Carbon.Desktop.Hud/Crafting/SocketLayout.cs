// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Rectangles of the forge window's socket tab (<see cref="SocketPanel"/>), shared by drawing and hit-testing.</summary>
internal static class SocketLayout
{
    private const float CellW = (ForgeAnvilLayout.ColumnW - ((Gem.Kinds - 1) * 6f)) / Gem.Kinds;
    private const float CellH = 30f;

    /// <summary>Gets socket row <paramref name="index"/>.</summary>
    internal static RectangleF SocketRect(float ox, float oy, int index) =>
        new(ox + ForgeAnvilLayout.ColumnX, oy + 194f + (index * 30f), ForgeAnvilLayout.ColumnW, 26f);

    /// <summary>Gets the gem cell of <paramref name="gem"/>: one column per kind, one row per level.</summary>
    internal static RectangleF GemRect(float ox, float oy, Gem gem) =>
        new(ox + ForgeAnvilLayout.ColumnX + ((int)gem.Kind * (CellW + 6f)), oy + 272f + ((gem.Level - 1) * (CellH + 3f)), CellW, CellH);
}
