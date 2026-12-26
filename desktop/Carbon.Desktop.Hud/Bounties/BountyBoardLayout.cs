// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// 2-column × 4-row layout geometry and hit-testing for the 8-tier daily bounty board modal (ADR-077).
/// </summary>
public static class BountyBoardLayout
{
    /// <summary>Maximum number of daily contract rank cards displayed.</summary>
    public const int MaxSlots = 8;

    /// <summary>Number of contract cards stacked per column.</summary>
    public const int RowsPerColumn = 4;

    /// <summary>Modal panel width in canvas units.</summary>
    public const float PanelW = 864f;

    /// <summary>Modal panel height in canvas units.</summary>
    public const float PanelH = UiMetrics.WindowContentTop + BannerH + UiMetrics.WindowCardGap + CardsH + UiMetrics.WindowCardGap + FooterH + UiMetrics.WindowInset;

    /// <summary>Where the name of the village stands below the panel's top: between the title and the rule.</summary>
    public const float VillageTop = 31f;

    /// <summary>Rule line height in canvas units.</summary>
    public const float BannerH = 20f;

    /// <summary>Width of each contract card.</summary>
    public const float CardW = (PanelW - (UiMetrics.WindowInset * 2f) - UiMetrics.WindowCardGap) / 2f;

    /// <summary>Height of each contract card.</summary>
    public const float CardH = 104f;

    /// <summary>Action button width.</summary>
    public const float ButtonW = 108f;

    /// <summary>Action button height.</summary>
    public const float ButtonH = 32f;

    private const float FooterH = 18f;
    private const float CardsH = (RowsPerColumn * CardH) + ((RowsPerColumn - 1) * UiMetrics.WindowCardGap);

    /// <summary>Computes the top-left origin of the centered bounty board panel.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Computes the outer panel rectangle.</summary>
    public static RectangleF PanelRect(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    /// <summary>Computes the close button rectangle.</summary>
    public static RectangleF CloseRect(float ox, float oy)
    {
        RectangleF panel = PanelRect(ox, oy);
        return UiWindowFrame.CloseRect(in panel);
    }

    /// <summary>The room in the header for the turns left and the active count, left of the close button.</summary>
    public static RectangleF CountersRect(float ox, float oy) => new(ox + (PanelW * 0.5f), oy + 9f, (PanelW * 0.5f) - 48f, 20f);

    /// <summary>Computes the rule line below the header.</summary>
    public static RectangleF BannerRect(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset, oy + UiMetrics.WindowContentTop, PanelW - (UiMetrics.WindowInset * 2f), BannerH);

    /// <summary>Computes the line under the cards that says how long the day lasts.</summary>
    public static RectangleF FooterRect(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset, oy + PanelH - UiMetrics.WindowInset - FooterH, PanelW - (UiMetrics.WindowInset * 2f), FooterH);

    /// <summary>Computes the contract card rectangle at <paramref name="index"/> (<c>0..7</c>).</summary>
    public static RectangleF CardRect(float ox, float oy, int index)
    {
        int col = index / RowsPerColumn;
        int row = index % RowsPerColumn;
        return new RectangleF(
            ox + UiMetrics.WindowInset + (col * (CardW + UiMetrics.WindowCardGap)),
            oy + UiMetrics.WindowContentTop + BannerH + UiMetrics.WindowCardGap + (row * (CardH + UiMetrics.WindowCardGap)),
            CardW,
            CardH);
    }

    /// <summary>Computes the line of the rank's word inside <paramref name="card"/>.</summary>
    public static RectangleF RankRect(RectangleF card) =>
        new(card.X + UiMetrics.CardInset, card.Y + UiMetrics.Space2, TextRect(card).Width, 16f);

    /// <summary>Computes the two-line box of the description or objective, clear of the action button.</summary>
    public static RectangleF TextRect(RectangleF card)
    {
        float left = card.X + UiMetrics.CardInset;
        return new RectangleF(left, card.Y + 28f, ActionRect(card).X - UiMetrics.CardInset - left, 36f);
    }

    /// <summary>Computes the goal gauge inside an accepted or completed card.</summary>
    public static RectangleF ProgressBarRect(RectangleF card)
    {
        RectangleF text = TextRect(card);
        return new RectangleF(text.X, text.Bottom + UiMetrics.Space1, text.Width, UiGauge.Thin);
    }

    /// <summary>Computes the line of the reward inside <paramref name="card"/>.</summary>
    public static RectangleF GoldFrameRect(RectangleF card)
    {
        RectangleF bar = ProgressBarRect(card);
        return new RectangleF(bar.X, bar.Bottom + UiMetrics.Space2, bar.Width, 16f);
    }

    /// <summary>Computes the action button rectangle inside <paramref name="card"/>.</summary>
    public static RectangleF ActionRect(RectangleF card) =>
        new(card.Right - ButtonW - UiMetrics.CardInset, card.Y + ((card.Height - ButtonH) * 0.5f), ButtonW, ButtonH);

    /// <summary>Returns <see langword="true"/> if <paramref name="mouse"/> is inside the modal panel.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return PanelRect(ox, oy).Contains(mouse);
    }

    /// <summary>Hit-tests the close button and contract action buttons.</summary>
    public static BountyBoardTarget HitTest(Vector2 mouse, int viewportWidth, int viewportHeight, int contractCount, out byte slotIndex)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        if (CloseRect(ox, oy).Contains(mouse))
        {
            slotIndex = 0;
            return BountyBoardTarget.Close;
        }

        int count = Math.Min(contractCount, MaxSlots);
        for (int i = 0; i < count; i++)
        {
            if (ActionRect(CardRect(ox, oy, i)).Contains(mouse))
            {
                slotIndex = (byte)i;
                return BountyBoardTarget.Action;
            }
        }

        slotIndex = 0;
        return BountyBoardTarget.None;
    }
}
