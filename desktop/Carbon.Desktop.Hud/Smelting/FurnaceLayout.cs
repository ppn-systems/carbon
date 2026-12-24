// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Smelting;

/// <summary>
/// Fixed layout of the furnace window (<see cref="FurnaceModalWidget"/>), shared by drawing and hit testing: the furnace
/// card on top (ore slot over the flame meter over the fuel slot, the progress arrow, the ingot slot), the bag below
/// (hotbar row, then the backpack).
/// </summary>
public static class FurnaceLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 520f;

    /// <summary>Window height.</summary>
    public const float PanelH = 482f;

    /// <summary>Bag slot edge.</summary>
    public const float BagSlot = 44f;

    /// <summary>Bag columns (the hotbar width).</summary>
    public const int BagColumns = PlayerInventoryLayout.HotbarCount;

    private const float BagGap = 4f;

    /// <summary>Gets the window's top-left corner, centred in the viewport.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the header furnace icon (hover shows the furnace name).</summary>
    public static RectangleF HeaderIconRect(float ox, float oy) => new(ox + 21f, oy + 3f, 26f, 26f);

    /// <summary>Gets the close button.</summary>
    public static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, PanelH));

    /// <summary>Gets the furnace card.</summary>
    public static RectangleF FurnaceCard(float ox, float oy) => new(ox + 16f, oy + 44f, PanelW - 32f, 192f);

    /// <summary>Gets the bag card.</summary>
    public static RectangleF BagCard(float ox, float oy) => new(ox + 16f, oy + 244f, PanelW - 32f, 222f);

    /// <summary>Gets the ore (input) slot.</summary>
    public static RectangleF InputRect(float ox, float oy) => new(ox + 112f, oy + 58f, 56f, 56f);

    /// <summary>Gets the flame meter between the ore and fuel slots.</summary>
    public static RectangleF FlameRect(float ox, float oy) => new(ox + 120f, oy + 116f, 40f, 40f);

    /// <summary>Gets the fuel slot.</summary>
    public static RectangleF FuelRect(float ox, float oy) => new(ox + 112f, oy + 158f, 56f, 56f);

    /// <summary>Gets the progress arrow.</summary>
    public static RectangleF ArrowRect(float ox, float oy) => new(ox + 196f, oy + 118f, 112f, 36f);

    /// <summary>Gets the ingot (output) slot.</summary>
    public static RectangleF OutputRect(float ox, float oy) => new(ox + 332f, oy + 102f, 68f, 68f);

    /// <summary>Gets the caption box left of a furnace slot (<c>Ore</c>, <c>Fuel</c>), right-aligned against it.</summary>
    public static RectangleF SideCaptionRect(RectangleF slot) => new(slot.X - 92f, slot.Y, 84f, slot.Height);

    /// <summary>Gets the caption box under the ingot slot.</summary>
    public static RectangleF OutputCaptionRect(float ox, float oy)
    {
        RectangleF output = OutputRect(ox, oy);
        return new RectangleF(output.X - 30f, output.Bottom + 4f, output.Width + 60f, 18f);
    }

    /// <summary>Gets the time-left line under the progress arrow.</summary>
    public static RectangleF TimeLeftRect(float ox, float oy)
    {
        RectangleF arrow = ArrowRect(ox, oy);
        return new RectangleF(arrow.X, arrow.Bottom + 6f, arrow.Width, 18f);
    }

    /// <summary>Gets the line under the arrow and ingot slot that says what each slot takes.</summary>
    public static RectangleF AcceptsRect(float ox, float oy) => new(ox + 180f, oy + 196f, PanelW - 204f, 18f);

    /// <summary>Gets the line that says why a cold furnace does not work.</summary>
    public static RectangleF StoppedRect(float ox, float oy) => new(ox + 180f, oy + 214f, PanelW - 204f, 18f);

    /// <summary>Gets bag slot <paramref name="index"/> (0..35: the hotbar row first, then the backpack).</summary>
    public static RectangleF BagRect(float ox, float oy, int index)
    {
        int row = index / BagColumns;
        int col = index % BagColumns;
        float width = (BagColumns * BagSlot) + ((BagColumns - 1) * BagGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);

        // The hotbar row sits a little apart from the backpack, as on the inventory screen.
        float y = oy + 256f + (row * (BagSlot + BagGap)) + (row > 0 ? 6f : 0f);
        return new RectangleF(x0 + (col * (BagSlot + BagGap)), y, BagSlot, BagSlot);
    }

    /// <summary>Gets what <paramref name="mouse"/> is over.</summary>
    /// <param name="mouse">Cursor position.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="index">The bag slot when the target is <see cref="FurnaceTarget.Bag"/>.</param>
    /// <returns>The target.</returns>
    public static FurnaceTarget HitTest(Vector2 mouse, int viewportWidth, int viewportHeight, out int index)
    {
        index = -1;
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        if (CloseRect(ox, oy).Contains(mouse))
        {
            return FurnaceTarget.Close;
        }

        if (InputRect(ox, oy).Contains(mouse))
        {
            return FurnaceTarget.Input;
        }

        if (FuelRect(ox, oy).Contains(mouse))
        {
            return FurnaceTarget.Fuel;
        }

        if (OutputRect(ox, oy).Contains(mouse))
        {
            return FurnaceTarget.Output;
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i).Contains(mouse))
            {
                index = i;
                return FurnaceTarget.Bag;
            }
        }

        return FurnaceTarget.None;
    }

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mouse);
    }
}
