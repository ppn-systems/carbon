// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The rectangles of the gem tab: the sockets on the stage's foot and their words beside it; under the stage the kinds of
/// gem, the levels of the chosen one and what it will do, or the gems a combine takes and the one that comes out.
/// </summary>
internal static class SocketLayout
{
    private const float SocketPitch = ItemCell.Medium + UiMetrics.Space3;
    private const float SocketFoot = ItemCell.Medium + UiMetrics.Space2;
    private const float SocketWordTop = 46f;
    private const float SocketWordPitch = 58f;
    private const float SocketWordHeight = 50f;
    private const float CombineOpenTop = 184f;
    private const float CombineOpenHeight = 26f;
    private const float GemTop = UiMetrics.Space3;
    private const float GemPitch = ItemCell.Medium + ItemCell.Gap;
    private const int KindColumns = 6;
    private const int KindRows = (Gem.Kinds + KindColumns - 1) / KindColumns;
    private const float KindsWidth = (KindColumns * GemPitch) - ItemCell.Gap;
    private const float LevelTop = GemTop + (KindRows * GemPitch) + UiMetrics.Space1;
    private const float LevelsWidth = (Gem.Levels * GemPitch) - ItemCell.Gap;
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

    /// <summary>The way to the combine page, at the foot of the notes beside the stage.</summary>
    internal static RectangleF CombineOpenRect(float ox, float oy) => GetNoteRect(ox, oy, CombineOpenTop, CombineOpenHeight);

    /// <summary>The word of socket <paramref name="index"/>, beside the stage.</summary>
    internal static RectangleF SocketWordRect(float ox, float oy, int index) => GetNoteRect(ox, oy, SocketWordTop + (index * SocketWordPitch), SocketWordHeight);

    /// <summary>Gets the cell of <paramref name="kind"/> in the grid of kinds.</summary>
    internal static RectangleF KindRect(float ox, float oy, GemKind kind) => new(
        ox + ColumnX + ((int)kind % KindColumns * GemPitch),
        oy + UnderStageY + GemTop + ((int)kind / KindColumns * GemPitch),
        ItemCell.Medium,
        ItemCell.Medium);

    /// <summary>Gets the cell of level <paramref name="level"/> of the shown kind, under the grid.</summary>
    internal static RectangleF LevelRect(float ox, float oy, int level) =>
        new(ox + ColumnX + ((level - 1) * GemPitch), oy + UnderStageY + LevelTop, ItemCell.Medium, ItemCell.Medium);

    /// <summary>Beside the grid: which kind is shown and how many of it the bag holds.</summary>
    internal static RectangleF KindWordRect(float ox, float oy)
    {
        float left = KindsWidth + UiMetrics.Space3;
        return new RectangleF(ox + ColumnX + left, oy + UnderStageY + GemTop, ColumnW - left, (KindRows * GemPitch) - ItemCell.Gap);
    }

    /// <summary>Beside the levels: what the choice does in this very piece.</summary>
    internal static RectangleF EffectRect(float ox, float oy)
    {
        float left = LevelsWidth + UiMetrics.Space3;
        return new RectangleF(ox + ColumnX + left, oy + UnderStageY + LevelTop + 4f, ColumnW - left, ItemCell.Medium - 4f);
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
