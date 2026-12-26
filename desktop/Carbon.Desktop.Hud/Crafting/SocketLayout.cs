// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Sockets;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The rectangles of the gem tab: the sockets on the stage's foot and their words beside it; under the stage the bag's
/// gems and what the chosen one will do, or the gems a combine takes and the one that comes out.
/// </summary>
internal static class SocketLayout
{
    private const float SocketPitch = ItemCell.Medium + UiMetrics.Space3;
    private const float SocketFoot = ItemCell.Medium + UiMetrics.Space2;
    private const float SocketWordTop = 46f;
    private const float SocketWordPitch = 58f;
    private const float SocketWordHeight = 50f;
    private const float GemTop = UiMetrics.Space3;
    private const float GemPitch = ItemCell.Medium + ItemCell.Gap;
    private const float GemsWidth = (Gem.Kinds * GemPitch) - ItemCell.Gap;
    private const float CombineTop = UiMetrics.Space4;
    private const float CombineArrow = 32f;

    /// <summary>Socket <paramref name="index"/> of <paramref name="count"/>, centred on the stage's foot.</summary>
    internal static RectangleF SocketRect(float ox, float oy, int index, int count)
    {
        RectangleF stage = GetStageRect(ox, oy);
        float width = (count * SocketPitch) - (SocketPitch - ItemCell.Medium);
        return new RectangleF(
            MathF.Floor(stage.X + ((stage.Width - width) * 0.5f)) + (index * SocketPitch), stage.Bottom - SocketFoot, ItemCell.Medium, ItemCell.Medium);
    }

    /// <summary>The word of socket <paramref name="index"/>, beside the stage.</summary>
    internal static RectangleF SocketWordRect(float ox, float oy, int index) => GetNoteRect(ox, oy, SocketWordTop + (index * SocketWordPitch), SocketWordHeight);

    /// <summary>Gets the gem cell of <paramref name="gem"/>: one column per kind, one row per level.</summary>
    internal static RectangleF GemRect(float ox, float oy, Gem gem) => new(
        ox + ColumnX + ((int)gem.Kind * GemPitch),
        oy + UnderStageY + GemTop + ((gem.Level - 1) * GemPitch),
        ItemCell.Medium,
        ItemCell.Medium);

    /// <summary>Beside the gems: what the choice does in this very piece.</summary>
    internal static RectangleF EffectRect(float ox, float oy)
    {
        float left = GemsWidth + UiMetrics.Space3;
        return new RectangleF(ox + ColumnX + left, oy + UnderStageY + GemTop, ColumnW - left, (Gem.Levels * GemPitch) - ItemCell.Gap);
    }

    /// <summary>Cell <paramref name="index"/> of the <paramref name="count"/> gems a combine takes; index <paramref name="count"/> is the gem that comes out.</summary>
    internal static RectangleF CombineRect(float ox, float oy, int index, int count)
    {
        float width = ((count + 1) * GemPitch) - ItemCell.Gap + CombineArrow;
        float left = MathF.Floor(ox + ColumnX + ((ColumnW - width) * 0.5f)) + (index * GemPitch) + (index == count ? CombineArrow : 0f);
        return new RectangleF(left, oy + UnderStageY + CombineTop, ItemCell.Medium, ItemCell.Medium);
    }

    /// <summary>The line under the combine row, or where a cut is explained.</summary>
    internal static RectangleF CombineWordRect(float ox, float oy) =>
        new(ox + ColumnX, oy + UnderStageY + CombineTop + ItemCell.Medium + UiMetrics.Space3, ColumnW, 40f);
}
