// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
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
    public const float PanelH = 496f;

    /// <summary>Outer padding inside the modal panel.</summary>
    public const float Pad = 18f;

    /// <summary>Header height in canvas units.</summary>
    public const float HeaderH = 42f;

    /// <summary>Rule banner height in canvas units.</summary>
    public const float BannerH = 26f;

    /// <summary>Horizontal gap between the two columns.</summary>
    public const float ColGap = 12f;

    /// <summary>Width of each contract card.</summary>
    public const float CardW = 408f;

    /// <summary>Height of each contract card.</summary>
    public const float CardH = 90f;

    /// <summary>Vertical gap between contract cards.</summary>
    public const float CardGap = 10f;

    /// <summary>Action button width.</summary>
    public const float ButtonW = 108f;

    /// <summary>Action button height.</summary>
    public const float ButtonH = 32f;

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

    /// <summary>Computes the daily remaining turns counter badge rectangle in the header.</summary>
    public static RectangleF TurnsBadgeRect(float ox, float oy) => new(ox + PanelW - 302f, oy + 9f, 122f, 24f);

    /// <summary>Computes the active quest counter badge rectangle in the header.</summary>
    public static RectangleF ActiveBadgeRect(float ox, float oy) => new(ox + PanelW - 172f, oy + 9f, 124f, 24f);

    /// <summary>Computes the rule banner rectangle below the header.</summary>
    public static RectangleF BannerRect(float ox, float oy) => new(ox + Pad, oy + HeaderH + 2f, PanelW - (Pad * 2f), BannerH);

    /// <summary>Computes the line under the cards that says how long the day lasts.</summary>
    public static RectangleF FooterRect(float ox, float oy) => new(ox + Pad, oy + PanelH - 24f, PanelW - (Pad * 2f), 18f);

    /// <summary>Computes the contract card rectangle at <paramref name="index"/> (<c>0..7</c>).</summary>
    public static RectangleF CardRect(float ox, float oy, int index)
    {
        int col = index / RowsPerColumn;
        int row = index % RowsPerColumn;
        return new RectangleF(
            ox + Pad + (col * (CardW + ColGap)),
            oy + HeaderH + BannerH + 12f + (row * (CardH + CardGap)),
            CardW,
            CardH);
    }

    /// <summary>Computes the tier crest emblem rectangle inside <paramref name="card"/>.</summary>
    public static RectangleF CrestRect(RectangleF card) =>
        new(card.X + 10f, card.Y + ((card.Height - 46f) * 0.5f), 46f, 46f);

    /// <summary>Computes the two-line box of the description or objective, clear of the action button.</summary>
    public static RectangleF TextRect(RectangleF card) =>
        new(card.X + 66f, card.Y + 22f, ActionRect(card).X - 6f - (card.X + 66f), 30f);

    /// <summary>Computes the recessed progress bar rectangle inside an accepted/completed card.</summary>
    public static RectangleF ProgressBarRect(RectangleF card) =>
        new(card.X + 66f, card.Y + 54f, 214f, 4f);

    /// <summary>Computes the framed mystery reward pool box inside <paramref name="card"/>.</summary>
    public static RectangleF GoldFrameRect(RectangleF card) =>
        new(card.X + 66f, card.Y + 62f, 214f, 22f);

    /// <summary>Computes the action button rectangle inside <paramref name="card"/>.</summary>
    public static RectangleF ActionRect(RectangleF card) =>
        new(card.X + card.Width - ButtonW - 10f, card.Y + ((card.Height - ButtonH) * 0.5f), ButtonW, ButtonH);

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
