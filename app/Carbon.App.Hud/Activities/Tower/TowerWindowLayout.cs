// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>Where the parts of the tower window are: the drawn tower on the left, the chosen floor on the right.</summary>
internal static class TowerWindowLayout
{
    public const float PanelW = 760f;
    public const float PanelH = 560f;

    /// <summary>The height of one floor of the drawn tower.</summary>
    public const float FloorH = 26f;

    /// <summary>How many floors of the tower are in sight.</summary>
    public const int VisibleFloors = 17;

    private const float LeftW = 300f;
    private const float StepW = 44f;
    private const float StepH = 28f;
    private const float ClaimW = 112f;
    private const float ClaimH = 32f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Tower(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + UiMetrics.WindowContentTop, LeftW, FloorH * VisibleFloors);

    /// <summary>Gets line <paramref name="row"/> of the drawn tower, from the top.</summary>
    public static RectangleF FloorRow(in RectangleF panel, int row)
    {
        RectangleF tower = Tower(in panel);
        return new RectangleF(tower.X, tower.Y + (row * FloorH), tower.Width, FloorH);
    }

    public static RectangleF Up(in RectangleF panel) => new(panel.X + UiMetrics.WindowInset, panel.Y + 500f, StepW, StepH);

    public static RectangleF Down(in RectangleF panel)
    {
        RectangleF up = Up(in panel);
        return new RectangleF(up.Right + UiMetrics.Space1, up.Y, StepW, StepH);
    }

    public static RectangleF Best(in RectangleF panel)
    {
        RectangleF down = Down(in panel);
        float left = down.Right + UiMetrics.Space2;
        return new RectangleF(left, down.Y, Tower(in panel).Right - left, down.Height);
    }

    /// <summary>Gets the line of the right page at <paramref name="y"/> from the window's top.</summary>
    public static RectangleF Line(in RectangleF panel, float y, float height)
    {
        float left = Tower(in panel).Right + UiMetrics.Space3;
        return new RectangleF(left, panel.Y + y, panel.Right - UiMetrics.WindowInset - left, height);
    }

    public static RectangleF Title(in RectangleF panel) => Line(in panel, UiMetrics.WindowContentTop, 26f);

    public static RectangleF Level(in RectangleF panel) => Line(in panel, 78f, 18f);

    public static RectangleF Difficulty(in RectangleF panel) => Line(in panel, 98f, 18f);

    public static RectangleF Time(in RectangleF panel) => Line(in panel, 118f, 18f);

    public static RectangleF Chest(in RectangleF panel) => Line(in panel, 142f, 212f);

    public static RectangleF Waiting(in RectangleF panel) => Line(in panel, 362f, 90f);

    public static RectangleF Reason(in RectangleF panel) => Line(in panel, 462f, 20f);

    public static RectangleF Climb(in RectangleF panel) => Line(in panel, 490f, 48f);

    public static RectangleF Claim(in RectangleF panel)
    {
        RectangleF waiting = Waiting(in panel);
        return new RectangleF(waiting.Right - ClaimW - UiMetrics.Space2, waiting.Y + 40f, ClaimW, ClaimH);
    }

    /// <summary>Where the bags stand below the chest card's top.</summary>
    public const float BagsTop = 56f;

    /// <summary>The room under one bag for its name.</summary>
    public const float BagNameW = 150f;

    /// <summary>Where the cells of what waits start below their card's top.</summary>
    public const float WaitingTop = 34f;

    /// <summary>Gets the cell of bag <paramref name="index"/> of <paramref name="count"/>, each over the middle of its share of the card.</summary>
    public static RectangleF Bag(in RectangleF chest, int index, int count)
    {
        float side = ItemCell.Side(ItemCellSize.Large);
        float middle = chest.X + (chest.Width * ((index * 2) + 1) / (count * 2));
        return new RectangleF(MathF.Floor(middle - (side * 0.5f)), chest.Y + BagsTop, side, side);
    }

    /// <summary>Gets the line of the name under a bag.</summary>
    public static RectangleF BagName(in RectangleF cell) => new(MathF.Floor(cell.Center.X - (BagNameW * 0.5f)), cell.Bottom + UiMetrics.Space2, BagNameW, 20f);

    /// <summary>Gets cell <paramref name="index"/> of what waits, in one line from <paramref name="card"/>'s left.</summary>
    public static RectangleF Cell(in RectangleF card, float top, int index)
    {
        float side = ItemCell.Side(ItemCellSize.Small);
        return new RectangleF(card.X + UiMetrics.CardInset + (index * (side + ItemCell.Gap)), card.Y + top, side, side);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
