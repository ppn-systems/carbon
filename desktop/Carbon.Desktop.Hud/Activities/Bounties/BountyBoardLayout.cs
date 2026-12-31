// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// Where the bounty board's parts stand (ADR-077): a wall of eight posters, four by two, and at its right the pane of the
/// chosen contract. Drawing, pointer and focus read the same rectangles.
/// </summary>
public static class BountyBoardLayout
{
    /// <summary>The posters on the wall.</summary>
    public const int MaxSlots = HudColumnLayout.BountyRows;

    /// <summary>The posters in a row.</summary>
    public const int Columns = 4;

    /// <summary>The panel's width in canvas units.</summary>
    public const float PanelW = 864f;

    /// <summary>The panel's height in canvas units.</summary>
    public const float PanelH = 540f;

    /// <summary>A poster's width.</summary>
    public const float PosterW = 116f;

    /// <summary>A poster's height.</summary>
    public const float PosterH = 208f;

    /// <summary>The pane's width.</summary>
    public const float PaneW = 336f;

    private const float LineH = 20f;
    private const float WallTop = UiMetrics.WindowContentTop + LineH + UiMetrics.WindowCardGap;
    private const float WallW = (Columns * PosterW) + ((Columns - 1) * UiMetrics.WindowCardGap);
    private const float WallH = (2f * PosterH) + UiMetrics.WindowCardGap;
    private const float FootH = 18f;
    private const float ButtonW = 200f;
    private const float ButtonH = 36f;

    /// <summary>Gets the panel, centred on the screen.</summary>
    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    /// <summary>Gets the close button.</summary>
    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    /// <summary>Gets the line above the wall, where the village is named.</summary>
    public static RectangleF Village(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + UiMetrics.WindowContentTop, WallW, LineH);

    /// <summary>Gets the line above the pane, where the turns left are told.</summary>
    public static RectangleF Turns(in RectangleF panel) =>
        new(Pane(in panel).X, panel.Y + UiMetrics.WindowContentTop, PaneW, LineH);

    /// <summary>Gets the poster of a slot.</summary>
    public static RectangleF Poster(in RectangleF panel, int slot) =>
        new(
            panel.X + UiMetrics.WindowInset + (slot % Columns * (PosterW + UiMetrics.WindowCardGap)),
            panel.Y + WallTop + (slot / Columns * (PosterH + UiMetrics.WindowCardGap)),
            PosterW,
            PosterH);

    /// <summary>Gets the pane of the chosen contract.</summary>
    public static RectangleF Pane(in RectangleF panel) =>
        new(panel.Right - UiMetrics.WindowInset - PaneW, panel.Y + WallTop, PaneW, WallH);

    /// <summary>Gets the stage at the head of the pane.</summary>
    public static RectangleF Stage(in RectangleF panel) => Row(in panel, 0f, 160f);

    /// <summary>Gets the line of the creature's name.</summary>
    public static RectangleF Name(in RectangleF panel) => Row(in panel, 172f, 24f);

    /// <summary>Gets the line of the rank under the name.</summary>
    public static RectangleF Rank(in RectangleF panel) => Row(in panel, 198f, 18f);

    /// <summary>Gets the line of the count, or of what there is to say about a sealed contract.</summary>
    public static RectangleF Goal(in RectangleF panel) => Row(in panel, 232f, 20f);

    /// <summary>Gets the gauge of the count.</summary>
    public static RectangleF Gauge(in RectangleF panel)
    {
        RectangleF row = Row(in panel, 258f, UiGaugeThick);
        return new RectangleF(row.X + UiMetrics.Space4, row.Y, row.Width - (UiMetrics.Space4 * 2f), row.Height);
    }

    /// <summary>Gets the caption over the reward.</summary>
    public static RectangleF RewardCaption(in RectangleF panel) => Row(in panel, 296f, 18f);

    /// <summary>Gets the line of the three things a contract may pay.</summary>
    public static RectangleF Reward(in RectangleF panel) => Row(in panel, 320f, 24f);

    /// <summary>Gets the chosen contract's button.</summary>
    public static RectangleF Button(in RectangleF panel)
    {
        RectangleF row = Row(in panel, 368f, ButtonH);
        return new RectangleF(MathF.Floor(row.Center.X - (ButtonW * 0.5f)), row.Y, ButtonW, ButtonH);
    }

    /// <summary>Gets the line under the button.</summary>
    public static RectangleF Note(in RectangleF panel) => Row(in panel, 408f, 16f);

    /// <summary>Gets the line under the wall that says how long the day lasts.</summary>
    public static RectangleF Footer(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Bottom - UiMetrics.WindowInset - FootH, PanelW - (UiMetrics.WindowInset * 2f), FootH);

    /// <summary>Whether <paramref name="mouse"/> is over the panel.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);

    /// <summary>What a press on <paramref name="mouse"/> would be on.</summary>
    /// <param name="mouse">The pointer.</param>
    /// <param name="panel">The panel.</param>
    /// <param name="posters">How many posters hang.</param>
    /// <param name="hasButton">Whether the pane draws a button.</param>
    /// <param name="slot">The poster's slot, else 0.</param>
    public static BountyBoardTarget HitTest(Vector2 mouse, in RectangleF panel, int posters, bool hasButton, out byte slot)
    {
        slot = 0;
        if (Close(in panel).Contains(mouse))
        {
            return BountyBoardTarget.Close;
        }

        for (int i = 0; i < Math.Min(posters, MaxSlots); i++)
        {
            if (Poster(in panel, i).Contains(mouse))
            {
                slot = (byte)i;
                return BountyBoardTarget.Poster;
            }
        }

        return hasButton && Button(in panel).Contains(mouse) ? BountyBoardTarget.Button : BountyBoardTarget.None;
    }

    private static float UiGaugeThick => 8f;

    private static RectangleF Row(in RectangleF panel, float top, float height)
    {
        RectangleF pane = Pane(in panel);
        return new RectangleF(pane.X, pane.Y + top, pane.Width, height);
    }
}
