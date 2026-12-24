// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>
/// Dynamic layout of the storage chest window (<see cref="ChestModalWidget"/>), shared by drawing and hit testing:
/// header bar with chest icon/title and close button, a 3 × 9 chest grid on top for single chests (27 slots) or
/// 6 × 9 for double chests (54 slots), and the 4 × 9 bag below (hotbar row, then backpack).
/// </summary>
public static class ChestLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 520f;

    /// <summary>Columns in both chest and bag grids.</summary>
    public const int Columns = PlayerInventoryLayout.HotbarCount;

    /// <summary>Chest slot rows for a single chest (27 / 9 = 3).</summary>
    public const int SingleChestRows = 3;

    /// <summary>Total slots displayed in a single chest grid.</summary>
    public const int SingleChestSlots = Columns * SingleChestRows;

    /// <summary>Chest slot rows for a double chest (54 / 9 = 6).</summary>
    public const int DoubleChestRows = 6;

    /// <summary>Total slots displayed in a double chest grid.</summary>
    internal const int DoubleChestSlots = Columns * DoubleChestRows;

    private const float HeaderH = 44f;
    private const float SlotGap = 4f;
    private const float HotbarGap = 6f;

    /// <summary>Gets the number of chest rows needed for <paramref name="capacity"/> (3 for single, 6 for double).</summary>
    public static int ChestRows(int capacity) =>
        Math.Clamp((capacity + Columns - 1) / Columns, SingleChestRows, DoubleChestRows);

    /// <summary>Gets the number of grid slots displayed for <paramref name="capacity"/> (27 or 54).</summary>
    public static int ChestSlots(int capacity) => ChestRows(capacity) * Columns;

    /// <summary>Gets the slot square size for <paramref name="capacity"/> (44px for single, 40px for double).</summary>
    public static float SlotEdge(int capacity) => capacity > SingleChestSlots ? 40f : 44f;

    /// <summary>Gets the panel height for <paramref name="capacity"/>.</summary>
    public static float PanelHeight(int capacity = SingleChestSlots)
    {
        LayoutMetrics m = Metrics(capacity);
        return HeaderH + m.ChestCardH + m.CardGap + m.BagCardH + m.BottomPad;
    }

    /// <summary>Gets the window's top-left corner centred in the viewport.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight, int capacity = SingleChestSlots) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelHeight(capacity)) * 0.5f));

    /// <summary>Gets the header chest icon bounds.</summary>
    public static RectangleF HeaderIconRect(float ox, float oy) => new(ox + 21f, oy + 4f, 24f, 24f);

    /// <summary>Gets the header title bounds.</summary>
    public static RectangleF TitleRect(float ox, float oy) => new(ox + 52f, oy + 7f, 160f, 22f);

    /// <summary>Gets the "take all" button.</summary>
    public static RectangleF TakeAllRect(float ox, float oy) => new(ox + PanelW - 310f, oy + 9f, 100f, 26f);

    /// <summary>Gets the "store what is already here" button.</summary>
    public static RectangleF StoreMatchingRect(float ox, float oy) => new(ox + PanelW - 204f, oy + 9f, 156f, 26f);

    /// <summary>Gets the close button bounds.</summary>
    public static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, 0f));

    /// <summary>Gets the upper card containing the chest slots.</summary>
    public static RectangleF ChestCard(float ox, float oy, int capacity = SingleChestSlots)
    {
        LayoutMetrics m = Metrics(capacity);
        return new RectangleF(ox + 16f, oy + HeaderH, PanelW - 32f, m.ChestCardH);
    }

    /// <summary>Gets the lower card containing the player's bag.</summary>
    public static RectangleF BagCard(float ox, float oy, int capacity = SingleChestSlots)
    {
        LayoutMetrics m = Metrics(capacity);
        return new RectangleF(ox + 16f, oy + HeaderH + m.ChestCardH + m.CardGap, PanelW - 32f, m.BagCardH);
    }

    /// <summary>Gets chest slot <paramref name="index"/> (<c>0..26</c> or <c>0..53</c>).</summary>
    public static RectangleF ChestSlotRect(float ox, float oy, int index, int capacity = SingleChestSlots)
    {
        LayoutMetrics m = Metrics(capacity);
        int row = index / Columns;
        int col = index % Columns;
        float width = (Columns * m.Slot) + ((Columns - 1) * SlotGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        float y = oy + HeaderH + m.CardPad + (row * (m.Slot + SlotGap));
        return new RectangleF(x0 + (col * (m.Slot + SlotGap)), y, m.Slot, m.Slot);
    }

    /// <summary>Gets bag slot <paramref name="index"/> (<c>0..35</c>: hotbar row first, then backpack).</summary>
    public static RectangleF BagRect(float ox, float oy, int index, int capacity = SingleChestSlots)
    {
        LayoutMetrics m = Metrics(capacity);
        int row = index / Columns;
        int col = index % Columns;
        float width = (Columns * m.Slot) + ((Columns - 1) * SlotGap);
        float x0 = ox + MathF.Floor((PanelW - width) * 0.5f);
        float bagTop = HeaderH + m.ChestCardH + m.CardGap + m.CardPad;
        float y = oy + bagTop + (row * (m.Slot + SlotGap)) + (row > 0 ? HotbarGap : 0f);
        return new RectangleF(x0 + (col * (m.Slot + SlotGap)), y, m.Slot, m.Slot);
    }

    /// <summary>Gets what <paramref name="mouse"/> is over inside the chest window.</summary>
    public static ChestTarget HitTest(Vector2 mouse, int viewportWidth, int viewportHeight, out int index, int capacity = SingleChestSlots)
    {
        index = -1;
        (float ox, float oy) = Origin(viewportWidth, viewportHeight, capacity);
        if (CloseRect(ox, oy).Contains(mouse))
        {
            return ChestTarget.Close;
        }

        if (TakeAllRect(ox, oy).Contains(mouse))
        {
            return ChestTarget.TakeAll;
        }

        if (StoreMatchingRect(ox, oy).Contains(mouse))
        {
            return ChestTarget.StoreMatching;
        }

        int chestSlots = ChestSlots(capacity);
        for (int i = 0; i < chestSlots; i++)
        {
            if (ChestSlotRect(ox, oy, i, capacity).Contains(mouse))
            {
                index = i;
                return ChestTarget.ChestSlot;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i, capacity).Contains(mouse))
            {
                index = i;
                return ChestTarget.BagSlot;
            }
        }

        return ChestTarget.None;
    }

    /// <summary>Gets whether <paramref name="mouse"/> is inside the window.</summary>
    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight, int capacity = SingleChestSlots)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight, capacity);
        return new RectangleF(ox, oy, PanelW, PanelHeight(capacity)).Contains(mouse);
    }

    private static LayoutMetrics Metrics(int capacity)
    {
        int chestRows = ChestRows(capacity);
        int bagRows = PlayerInventoryLayout.BagLimit / Columns;
        float slot = SlotEdge(capacity);
        bool isDouble = capacity > SingleChestSlots;
        float cardPad = isDouble ? 10f : 12f;
        float cardGap = isDouble ? 8f : 10f;
        float bottomPad = isDouble ? 14f : 16f;
        float chestCardH = (cardPad * 2f) + (chestRows * slot) + ((chestRows - 1) * SlotGap);
        float bagCardH = (cardPad * 2f) + (bagRows * slot) + ((bagRows - 1) * SlotGap) + HotbarGap;
        return new LayoutMetrics(slot, cardPad, cardGap, bottomPad, chestCardH, bagCardH);
    }

    private readonly record struct LayoutMetrics(
        float Slot,
        float CardPad,
        float CardGap,
        float BottomPad,
        float ChestCardH,
        float BagCardH);
}
