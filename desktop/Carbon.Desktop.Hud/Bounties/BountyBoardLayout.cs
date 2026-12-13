// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Layout geometry and hit-testing for the daily bounty board modal (ADR-077).
/// </summary>
public static class BountyBoardLayout
{
    /// <summary>Maximum number of daily contract cards displayed.</summary>
    public const int MaxSlots = 4;

    /// <summary>Modal panel width in canvas units.</summary>
    public const float PanelW = 560f;

    /// <summary>Modal panel height in canvas units.</summary>
    public const float PanelH = 400f;

    /// <summary>Outer padding inside the modal panel.</summary>
    public const float Pad = 18f;

    /// <summary>Header height in canvas units.</summary>
    public const float HeaderH = 38f;

    /// <summary>Height of each contract card.</summary>
    public const float CardH = 74f;

    /// <summary>Vertical gap between contract cards.</summary>
    public const float CardGap = 8f;

    /// <summary>Action button width.</summary>
    public const float ButtonW = 104f;

    /// <summary>Action button height.</summary>
    public const float ButtonH = 28f;

    /// <summary>Computes the top-left origin of the centered bounty board panel.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Computes the outer panel rectangle.</summary>
    public static RectangleF PanelRect(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    /// <summary>Computes the close button rectangle.</summary>
    public static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 34f, oy + 8f, 26f, 24f);

    /// <summary>Computes the contract card rectangle at <paramref name="index"/>.</summary>
    public static RectangleF CardRect(float ox, float oy, int index) =>
        new(ox + Pad, oy + HeaderH + 10f + (index * (CardH + CardGap)), PanelW - (Pad * 2f), CardH);

    /// <summary>Computes the action button rectangle inside <paramref name="card"/>.</summary>
    public static RectangleF ActionRect(RectangleF card) =>
        new(card.X + card.Width - ButtonW - 12f, card.Y + ((card.Height - ButtonH) * 0.5f), ButtonW, ButtonH);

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
