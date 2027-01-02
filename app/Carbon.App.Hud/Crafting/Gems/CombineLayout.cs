// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The rectangles of the combine tab (ADR-226): the carried kinds and rough gems on the left; on the right the carried
/// levels of the chosen kind, three gems running into the next, what the gem gives now and after, and the two buttons.
/// </summary>
internal static class CombineLayout
{
    private const float Inset = UiMetrics.CardInset;
    private const float KindPitch = ItemCell.Medium + ItemCell.Gap;
    private const int KindColumns = 3;
    private const float KindsWidth = (KindColumns * KindPitch) - ItemCell.Gap;
    private const float RightLeft = Inset + KindsWidth + 20f;
    private const float LevelPitch = ItemCell.Medium + ItemCell.Gap;
    private const float StageTop = 68f;
    private const float StageHeight = 180f;
    private const float ArrowHeight = 40f;
    private const float TakenSize = ItemCell.Large;
    private const float MadeSize = 92f;
    private const float EffectTop = 260f;
    private const float ButtonTop = 350f;
    private const float ButtonWidth = 232f;
    private const float ButtonHeight = 32f;

    /// <summary>The cell of a carried kind, by its place among the kinds the bag holds.</summary>
    internal static RectangleF KindRect(float ox, float oy, int place) =>
        At(ox, oy, Inset + (place % KindColumns * KindPitch), Inset + (place / KindColumns * KindPitch), ItemCell.Medium, ItemCell.Medium);

    /// <summary>The word over the rough gems, which stand right under the last row of <paramref name="kinds"/> kinds.</summary>
    internal static RectangleF RoughWordRect(float ox, float oy, int kinds) => At(ox, oy, Inset, RoughTop(kinds), KindsWidth, 20f);

    internal static RectangleF RoughRect(float ox, float oy, int kinds) => At(ox, oy, Inset, RoughTop(kinds) + 24f, ItemCell.Medium, ItemCell.Medium);

    internal static RectangleF CutRect(float ox, float oy, int kinds) => At(
        ox, oy, Inset + ItemCell.Medium + UiMetrics.Space2, RoughTop(kinds) + 30f, KindsWidth - ItemCell.Medium - UiMetrics.Space2, ButtonHeight);

    internal static RectangleF CutHintRect(float ox, float oy, int kinds) => At(ox, oy, Inset, RoughTop(kinds) + 76f, KindsWidth, 34f);

    /// <summary>The picked gem and its count, on one line with the <paramref name="levels"/> level cells before it.</summary>
    internal static RectangleF TitleRect(float ox, float oy, int levels)
    {
        float left = RightLeft + (levels * LevelPitch) - ItemCell.Gap + UiMetrics.Space3;
        return At(ox, oy, left, Inset, RightLeft + RightWidth(ox, oy) - left, ItemCell.Medium);
    }

    /// <summary>The cell of a carried level: they stand in a row from the edge the page's words start at.</summary>
    internal static RectangleF LevelRect(float ox, float oy, int place) =>
        At(ox, oy, RightLeft + (place * LevelPitch), Inset, ItemCell.Medium, ItemCell.Medium);

    /// <summary>The arrow on the stage, from the gems that are taken to the one that is made.</summary>
    internal static RectangleF ArrowRect(float ox, float oy)
    {
        RectangleF stage = StageRect(ox, oy);
        float left = TakenRect(ox, oy, 2).Right + UiMetrics.Space4;
        float right = MadeRect(ox, oy).X - UiMetrics.Space4;
        return new RectangleF(left, MathF.Floor(stage.Y + ((stage.Height - ArrowHeight) * 0.5f)), right - left, ArrowHeight);
    }

    /// <summary>The two lines of the tab with no gem, centred in the card: what is missing and where it comes from.</summary>
    internal static RectangleF EmptyRect(float ox, float oy, int line) =>
        At(ox, oy, Inset, line == 0 ? 130f : 156f, GetWideCardRect(ox, oy).Width - (2f * Inset), line == 0 ? 22f : 40f);

    internal static RectangleF StageRect(float ox, float oy) => At(ox, oy, RightLeft, StageTop, RightWidth(ox, oy), StageHeight);

    /// <summary>Where one of the three gems a combination takes stands: two above one another and one nearer the result.</summary>
    internal static RectangleF TakenRect(float ox, float oy, int index)
    {
        RectangleF stage = StageRect(ox, oy);
        float left = stage.X + (index == 2 ? 132f : 52f);
        float top = stage.Y + (index == 0 ? 14f : index == 1 ? stage.Height - TakenSize - 14f : (stage.Height - TakenSize) * 0.5f);
        return new RectangleF(MathF.Floor(left), MathF.Floor(top), TakenSize, TakenSize);
    }

    internal static RectangleF MadeRect(float ox, float oy)
    {
        RectangleF stage = StageRect(ox, oy);
        return new RectangleF(MathF.Floor(stage.Right - MadeSize - 60f), MathF.Floor(stage.Y + ((stage.Height - MadeSize) * 0.5f)), MadeSize, MadeSize);
    }

    /// <summary>What the chosen gem gives now (column 0) and what the next gives (column 1).</summary>
    internal static RectangleF EffectRect(float ox, float oy, int column, int line)
    {
        float width = MathF.Floor((RightWidth(ox, oy) - UiMetrics.Space3) * 0.5f);
        float top = EffectTop + (line == 0 ? 0f : 18f + ((line - 1) * 30f));
        return At(ox, oy, RightLeft + (column * (width + UiMetrics.Space3)), top, width, line == 0 ? 18f : 30f);
    }

    internal static RectangleF OneRect(float ox, float oy) => Button(ox, oy, 0);

    internal static RectangleF AllRect(float ox, float oy) => Button(ox, oy, 1);

    internal static RectangleF ReasonRect(float ox, float oy) => At(ox, oy, RightLeft, ButtonTop + ButtonHeight + 4f, RightWidth(ox, oy), 20f);

    private static RectangleF Button(float ox, float oy, int index)
    {
        float gap = RightWidth(ox, oy) - (ButtonWidth * 2f);
        return At(ox, oy, RightLeft + (index * (ButtonWidth + gap)), ButtonTop, ButtonWidth, ButtonHeight);
    }

    private static float RoughTop(int kinds) => Inset + ((kinds + KindColumns - 1) / KindColumns * KindPitch) + UiMetrics.Space3;

    private static float RightWidth(float ox, float oy) => GetWideCardRect(ox, oy).Width - RightLeft - Inset;

    private static RectangleF At(float ox, float oy, float left, float top, float width, float height)
    {
        RectangleF card = GetWideCardRect(ox, oy);
        return new RectangleF(card.X + left, card.Y + top, width, height);
    }
}
