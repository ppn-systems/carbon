// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>
/// Fixed layout of the storage chest window (<see cref="ChestModalWidget"/>), shared by drawing and hit testing:
/// header bar with chest icon/title and close button, a 2 × 9 chest grid on top (18 slots), and the 4 × 9 bag below
/// (hotbar row, then backpack).
/// </summary>
public static class ChestLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 520f;

    /// <summary>Window height.</summary>
    public const float PanelH = 446f;

    /// <summary>Slot edge length for both chest and bag grids.</summary>
    public const float SlotSize = 44f;

    /// <summary>Columns in both chest and bag grids.</summary>
    public const int Columns = PlayerInventoryLayout.HotbarCount;

    /// <summary>Chest slot rows (18 / 9 = 2).</summary>
    public const int ChestRows = 2;

    /// <summary>Total slots displayed in the chest grid.</summary>
    public const int ChestSlots = Columns * ChestRows;

    private const float SlotGap = 4f;

    /// <summary>Gets the window's top-left corner centred in the viewport.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the header chest icon bounds.</summary>
    public static RectangleF HeaderIconRect(float ox, float oy) => new(ox + 21f, oy + 4f, 24f, 24f);

    /// <summary>Gets the header title bounds.</summary>
    public static RectangleF TitleRect(float ox, float oy) => new(ox + 52f, oy + 7f, 280f, 22f);

    /// <summary>Gets the close button bounds.</summary>
    public static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 34f, oy + 10f, 24f, 24f);

    /// <summary>Gets the upper card containing the 18 chest slots.</summary>
    public static RectangleF ChestCard(float ox, float oy) => new(ox + 16f, oy + 44f, PanelW - 32f, 152f);

    /// <summary>Gets the lower card containing the player's bag.</summary>
    public static RectangleF BagCard(float ox, float oy) => new(ox + 16f, oy + 206f, PanelW - 32f, 224f);

    /// <summary>Gets the how-to line along the bottom of the chest card.</summary>
    public static RectangleF HintRect(float ox, float oy)
    {
        RectangleF card = ChestCard(ox, oy);
        return new RectangleF(card.X + 8f, card.Bottom - 22f, card.Width - 16f, 18f);
    }

    /// <summary>Gets chest slot <paramref name="index"/> (<c>0..17</c>).</summary>
    public static RectangleF ChestSlotRect(float ox, float oy, int index)
    {
        int row = index / Columns;
        int col = index % Columns;
        float width = (Columns * SlotSize) + ((Columns - 1) * SlotGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        float y = oy + 58f + (row * (SlotSize + SlotGap));
        return new RectangleF(x0 + (col * (SlotSize + SlotGap)), y, SlotSize, SlotSize);
    }

    /// <summary>Gets bag slot <paramref name="index"/> (<c>0..35</c>: hotbar row first, then backpack).</summary>
    public static RectangleF BagRect(float ox, float oy, int index)
    {
        int row = index / Columns;
        int col = index % Columns;
        float width = (Columns * SlotSize) + ((Columns - 1) * SlotGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        float y = oy + 218f + (row * (SlotSize + SlotGap)) + (row > 0 ? 6f : 0f);
        return new RectangleF(x0 + (col * (SlotSize + SlotGap)), y, SlotSize, SlotSize);
    }

    /// <summary>Gets what <paramref name="mouse"/> is over inside the chest window.</summary>
    public static ChestTarget HitTest(Vector2 mouse, int viewportWidth, int viewportHeight, out int index)
    {
        index = -1;
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        if (CloseRect(ox, oy).Contains(mouse))
        {
            return ChestTarget.Close;
        }

        for (int i = 0; i < ChestSlots; i++)
        {
            if (ChestSlotRect(ox, oy, i).Contains(mouse))
            {
                index = i;
                return ChestTarget.ChestSlot;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i).Contains(mouse))
            {
                index = i;
                return ChestTarget.BagSlot;
            }
        }

        return ChestTarget.None;
    }

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mouse);
    }
}
