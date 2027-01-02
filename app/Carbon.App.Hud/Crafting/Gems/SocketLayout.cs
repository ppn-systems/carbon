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
/// gem, the levels of the chosen one and what it will do.
/// </summary>
internal static class SocketLayout
{
    private const float SocketPitch = ItemCell.Medium + UiMetrics.Space3;
    private const float SocketFoot = ItemCell.Medium + UiMetrics.Space2;
    private const float SocketWordTop = 44f;
    private const float SocketWordPitch = 42f;
    private const float SocketWordHeight = 40f;
    private const float CombineOpenTop = 184f;
    private const float CombineOpenHeight = 26f;
    private const float GemTop = UiMetrics.Space1;

    // The levels stand apart from the kinds above them, so the two do not read as one grid.
    private const float LevelGap = UiMetrics.Space3;
    private const float GemPitch = ItemCell.Medium + ItemCell.Gap;
    private const int KindColumns = 6;
    private const float WordGap = UiMetrics.Space3;
    private const float CarriedTop = 22f;
    private const float EffectTop = 44f;
    private const float OpenTop = 90f;
    private const float OpenHeight = 28f;
    private const float OpenWidth = 180f;

    /// <summary>Socket <paramref name="index"/> of <paramref name="count"/>, centred on the stage's foot.</summary>
    internal static RectangleF SocketRect(float ox, float oy, int index, int count)
    {
        RectangleF stage = GetStageRect(ox, oy);
        float width = (count * SocketPitch) - (SocketPitch - ItemCell.Medium);
        return new RectangleF(
            MathF.Floor(stage.X + ((stage.Width - width) * 0.5f)) + (index * SocketPitch), stage.Bottom - SocketFoot, ItemCell.Medium, ItemCell.Medium);
    }

    /// <summary>The way to the combine tab while there is no shelf, at the foot of the notes beside the stage.</summary>
    internal static RectangleF CombineOpenRect(float ox, float oy) => GetNoteRect(ox, oy, CombineOpenTop, CombineOpenHeight);

    /// <summary>The word of socket <paramref name="index"/>, beside the stage.</summary>
    internal static RectangleF SocketWordRect(float ox, float oy, int index) => GetNoteRect(ox, oy, SocketWordTop + (index * SocketWordPitch), SocketWordHeight);

    /// <summary>The cell of a carried kind, by its place among the kinds the bag holds.</summary>
    internal static RectangleF KindRect(float ox, float oy, int place) => new(
        ox + ColumnX + (place % KindColumns * GemPitch),
        oy + UnderStageY + GemTop + (place / KindColumns * GemPitch),
        ItemCell.Medium,
        ItemCell.Medium);

    /// <summary>The cell of a carried level of the shown kind, under the rows of kinds.</summary>
    internal static RectangleF LevelRect(float ox, float oy, ShelfShape shape, int place)
    {
        int rows = (shape.Kinds + KindColumns - 1) / KindColumns;
        return new RectangleF(
            ox + ColumnX + (place * GemPitch), oy + UnderStageY + GemTop + (rows * GemPitch) - ItemCell.Gap + LevelGap, ItemCell.Medium, ItemCell.Medium);
    }

    /// <summary>Where the shelf says that the bag holds no gem.</summary>
    internal static RectangleF NoGemRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY + GemTop, ColumnW, 40f);

    /// <summary>Which kind is shown, level with the first row of the shelf.</summary>
    internal static RectangleF KindWordRect(float ox, float oy, ShelfShape shape) => Word(ox, oy, shape, 0f, 20f);

    /// <summary>How many of the shown kind the bag holds.</summary>
    internal static RectangleF CarriedRect(float ox, float oy, ShelfShape shape) => Word(ox, oy, shape, CarriedTop, 18f);

    /// <summary>What the choice does in this very piece.</summary>
    internal static RectangleF EffectRect(float ox, float oy, ShelfShape shape) => Word(ox, oy, shape, EffectTop, 40f);

    /// <summary>The way to the combine tab, under the shelf's words.</summary>
    internal static RectangleF ShelfOpenRect(float ox, float oy, ShelfShape shape)
    {
        if (shape.Kinds == 0)
        {
            return new RectangleF(ox + ColumnX, NoGemRect(ox, oy).Bottom + UiMetrics.Space2, OpenWidth, OpenHeight);
        }

        RectangleF word = Word(ox, oy, shape, OpenTop, OpenHeight);
        return word with { Width = MathF.Min(OpenWidth, word.Width) };
    }

    // Every word of the shelf starts at one edge, right after its widest row of cells.
    private static RectangleF Word(float ox, float oy, ShelfShape shape, float top, float height)
    {
        int columns = Math.Max(Math.Min(shape.Kinds, KindColumns), shape.Levels);
        float left = (columns * GemPitch) - ItemCell.Gap + WordGap;
        return new RectangleF(ox + ColumnX + left, oy + UnderStageY + GemTop + top, ColumnW - left, height);
    }
}
