// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The rectangles of the gem tab under its stage: the piece's sockets, the bag's gems and what the gem will do.</summary>
internal static class SocketLayout
{
    private const float SocketY = 240f;
    private const float GemY = 292f;
    private const float GemPitch = 46f;
    private const float EffectY = 430f;
    private const float SocketWidth = ForgeAnvilLayout.ColumnW / 2f;

    /// <summary>Socket <paramref name="index"/>: its cell, and the room beside it for its word.</summary>
    internal static RectangleF SocketRect(float ox, float oy, int index) =>
        new(ox + ForgeAnvilLayout.ColumnX + (index * SocketWidth), oy + SocketY, ItemCell.Medium, ItemCell.Medium);

    internal static RectangleF SocketWordRect(float ox, float oy, int index)
    {
        RectangleF cell = SocketRect(ox, oy, index);
        return new RectangleF(cell.Right + UiMetrics.Space2, cell.Y + 6f, SocketWidth - ItemCell.Medium - (UiMetrics.Space2 * 2f), 34f);
    }

    /// <summary>Gets the gem cell of <paramref name="gem"/>: one column per kind, one row per level.</summary>
    internal static RectangleF GemRect(float ox, float oy, Gem gem)
    {
        const float Pitch = ItemCell.Medium + UiMetrics.Space2;
        float left = (ForgeAnvilLayout.ColumnW - ((Gem.Kinds * Pitch) - UiMetrics.Space2)) * 0.5f;
        return new RectangleF(
            ox + ForgeAnvilLayout.ColumnX + left + ((int)gem.Kind * Pitch),
            oy + GemY + ((gem.Level - 1) * GemPitch),
            ItemCell.Medium,
            ItemCell.Medium);
    }

    internal static RectangleF EffectRect(float ox, float oy) =>
        new(ox + ForgeAnvilLayout.ColumnX, oy + EffectY, ForgeAnvilLayout.ColumnW, 34f);
}
