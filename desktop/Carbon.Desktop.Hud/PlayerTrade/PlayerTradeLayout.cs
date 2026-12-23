// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>
/// Fixed layout of the player trade window (<see cref="PlayerTradeModalWidget"/>, ADR-059), shared by drawing and hit
/// testing: my offer (left) and the partner's (right), each a 3 × 3 grid over a gold row; the Lock, Confirm and Cancel
/// buttons; and the bag to offer from.
/// </summary>
public static class PlayerTradeLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 560f;

    /// <summary>Window height.</summary>
    public const float PanelH = 556f;

    /// <summary>Offer slot edge.</summary>
    public const float OfferSlot = 50f;

    /// <summary>Bag slot edge.</summary>
    public const float BagSlot = 38f;

    /// <summary>Offer grid columns (and rows).</summary>
    public const int OfferColumns = 3;

    /// <summary>Bag columns (the hotbar width).</summary>
    public const int BagColumns = PlayerInventoryLayout.HotbarCount;

    private const float OfferGap = 6f;
    private const float BagGap = 4f;
    private const float CardW = (PanelW - 48f) * 0.5f;

    /// <summary>Gets the gold each chip adds (left click) or takes away (right click); the chip after them clears.</summary>
    public static ReadOnlySpan<long> GoldSteps => [1L, 10L, 100L, 1_000L];

    /// <summary>Gets the number of gold chips (the steps and the clear chip).</summary>
    public static int GoldChipCount => GoldSteps.Length + 1;

    /// <summary>Gets the window's top-left corner, centred in the viewport.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the close cross (same as Cancel).</summary>
    public static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, PanelH));

    /// <summary>Gets the header trade icon.</summary>
    public static RectangleF HeaderIconRect(float ox, float oy) => new(ox + 18f, oy + 8f, 26f, 26f);

    /// <summary>Gets my offer card (<paramref name="mine"/>) or the partner's.</summary>
    public static RectangleF OfferCard(float ox, float oy, bool mine) => new(ox + 16f + (mine ? 0f : CardW + 16f), oy + 42f, CardW, 260f);

    /// <summary>Gets the lock and confirm badges in the corner of an offer card.</summary>
    public static RectangleF BadgeRect(float ox, float oy, bool mine, int index)
    {
        RectangleF card = OfferCard(ox, oy, mine);
        return new RectangleF(card.Right - 30f - (index * 28f), card.Y + 8f, 24f, 24f);
    }

    /// <summary>Gets offer slot <paramref name="index"/> (0..8) of my offer or the partner's.</summary>
    public static RectangleF OfferRect(float ox, float oy, bool mine, int index)
    {
        RectangleF card = OfferCard(ox, oy, mine);
        float width = (OfferColumns * OfferSlot) + ((OfferColumns - 1) * OfferGap);
        float x0 = card.X + MathF.Floor((card.Width - width) * 0.5f);
        int row = index / OfferColumns;
        int col = index % OfferColumns;
        return new RectangleF(x0 + (col * (OfferSlot + OfferGap)), card.Y + 32f + (row * (OfferSlot + OfferGap)), OfferSlot, OfferSlot);
    }

    /// <summary>Gets the gold amount row of an offer card.</summary>
    public static RectangleF GoldRect(float ox, float oy, bool mine)
    {
        RectangleF card = OfferCard(ox, oy, mine);
        return new RectangleF(card.X + 12f, card.Y + 200f, card.Width - 24f, 26f);
    }

    /// <summary>Gets gold chip <paramref name="index"/> under my gold row.</summary>
    public static RectangleF GoldChipRect(float ox, float oy, int index)
    {
        RectangleF gold = GoldRect(ox, oy, mine: true);
        float w = MathF.Floor((gold.Width - ((GoldChipCount - 1) * 4f)) / GoldChipCount);
        return new RectangleF(gold.X + (index * (w + 4f)), gold.Bottom + 4f, w, 24f);
    }

    /// <summary>Gets the Lock, Confirm or Cancel button.</summary>
    public static RectangleF ButtonRect(float ox, float oy, PlayerTradeTarget button)
    {
        const float W = 120f;
        const float Gap = 14f;
        float x0 = ox + MathF.Floor((PanelW - ((3f * W) + (2f * Gap))) * 0.5f);
        int index = button == PlayerTradeTarget.Lock ? 0 : button == PlayerTradeTarget.Confirm ? 1 : 2;
        return new RectangleF(x0 + (index * (W + Gap)), oy + 312f, W, 36f);
    }

    /// <summary>Gets the bag card.</summary>
    public static RectangleF BagCard(float ox, float oy) => new(ox + 16f, oy + 358f, PanelW - 32f, PanelH - 374f);

    /// <summary>Gets bag slot <paramref name="index"/> (0..35: the hotbar row first, then the backpack).</summary>
    public static RectangleF BagRect(float ox, float oy, int index)
    {
        int row = index / BagColumns;
        int col = index % BagColumns;
        float width = (BagColumns * BagSlot) + ((BagColumns - 1) * BagGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        float y = oy + 368f + (row * (BagSlot + BagGap)) + (row > 0 ? 6f : 0f);
        return new RectangleF(x0 + (col * (BagSlot + BagGap)), y, BagSlot, BagSlot);
    }

    /// <summary>Gets what <paramref name="mouse"/> is over.</summary>
    /// <param name="mouse">Cursor position.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="index">The slot or chip index, when the target has one.</param>
    /// <returns>The target.</returns>
    public static PlayerTradeTarget HitTest(Vector2 mouse, int viewportWidth, int viewportHeight, out int index)
    {
        index = -1;
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        if (CloseRect(ox, oy).Contains(mouse))
        {
            return PlayerTradeTarget.Cancel;
        }

        foreach (PlayerTradeTarget button in (ReadOnlySpan<PlayerTradeTarget>)[PlayerTradeTarget.Lock, PlayerTradeTarget.Confirm, PlayerTradeTarget.Cancel])
        {
            if (ButtonRect(ox, oy, button).Contains(mouse))
            {
                return button;
            }
        }

        for (int i = 0; i < OfferColumns * OfferColumns; i++)
        {
            if (OfferRect(ox, oy, mine: true, i).Contains(mouse))
            {
                index = i;
                return PlayerTradeTarget.MyOffer;
            }

            if (OfferRect(ox, oy, mine: false, i).Contains(mouse))
            {
                index = i;
                return PlayerTradeTarget.TheirOffer;
            }
        }

        for (int i = 0; i < GoldChipCount; i++)
        {
            if (GoldChipRect(ox, oy, i).Contains(mouse))
            {
                index = i;
                return PlayerTradeTarget.GoldChip;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i).Contains(mouse))
            {
                index = i;
                return PlayerTradeTarget.Bag;
            }
        }

        return PlayerTradeTarget.None;
    }

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mouse);
    }
}
