// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>
/// Where everything of the storage chest window is (ADR-072), shared by drawing, clicking and focus: the two header
/// buttons, the card with the chest's rooms (3 rows of 9, or 6 for a double chest) and the bag below it.
/// </summary>
public readonly record struct ChestLayout
{
    /// <summary>The width of the window.</summary>
    public const float Width = 484f;
    /// <summary>Rooms of a single chest.</summary>
    public const int SingleChestSlots = BagGrid.Columns * 3;
    /// <summary>Rooms of a double chest.</summary>
    public const int DoubleChestSlots = BagGrid.Columns * 6;

    private const float HeaderButtonHeight = 26f;
    private const float TakeAllWidth = 96f;
    private const float StoreWidth = 150f;

    private ChestLayout(Vector2 origin, int rooms)
    {
        this.Rooms = rooms;
        float inner = Width - (2f * UiMetrics.WindowInset);
        float left = origin.X + UiMetrics.WindowInset;
        float top = origin.Y + UiMetrics.WindowContentTop;
        float roomsTop = top + UiMetrics.CardInset + CaptionLine.Height;
        float cardHeight = (2f * UiMetrics.CardInset) + CaptionLine.Height + new CellGrid(default, ItemCellSize.Medium, rooms).Height;
        this.ChestCard = new RectangleF(left, top, inner, cardHeight);
        this.Slots = new CellGrid(new Vector2(left + UiMetrics.CardInset, roomsTop), ItemCellSize.Medium, rooms);
        this.Bag = new BagPane(new Vector2(left, this.ChestCard.Bottom + UiMetrics.WindowCardGap), ItemCellSize.Medium);
        this.Window = new RectangleF(origin.X, origin.Y, Width, this.Bag.Card.Bottom + UiMetrics.WindowInset - origin.Y);
    }

    /// <summary>Gets how many rooms the window shows: 27 or 54.</summary>
    public int Rooms { get; }

    /// <summary>Gets the window.</summary>
    public RectangleF Window { get; }

    /// <summary>Gets the close cross.</summary>
    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    /// <summary>Gets the header button that stores what the chest already holds.</summary>
    public RectangleF StoreMatching =>
        new(this.Close.X - UiMetrics.Space2 - StoreWidth, this.Window.Y + UiMetrics.Space2 - 2f, StoreWidth, HeaderButtonHeight);

    /// <summary>Gets the header button that empties the chest into the bag.</summary>
    public RectangleF TakeAll =>
        new(this.StoreMatching.X - UiMetrics.Space2 - TakeAllWidth, this.StoreMatching.Y, TakeAllWidth, HeaderButtonHeight);

    /// <summary>Gets the card with the chest rooms.</summary>
    public RectangleF ChestCard { get; }

    internal CellGrid Slots { get; }

    internal BagPane Bag { get; }

    /// <summary>Lays the window out centred on the viewport.</summary>
    public static ChestLayout For(int viewportWidth, int viewportHeight, int capacity = SingleChestSlots)
    {
        int rooms = capacity > SingleChestSlots ? DoubleChestSlots : SingleChestSlots;
        float height = new ChestLayout(default, rooms).Window.Height;
        return new ChestLayout(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - height) * 0.5f)), rooms);
    }

    /// <summary>Gets where chest room <paramref name="index"/> is.</summary>
    public RectangleF SlotRect(int index) => this.Slots.SlotRect(index);

    /// <summary>Gets where bag slot <paramref name="slot"/> is.</summary>
    public RectangleF BagRect(int slot) => this.Bag.SlotRect(slot);

    /// <summary>Gets what is under <paramref name="point"/> and, for a cell, its index.</summary>
    public ChestTarget HitTest(Vector2 point, out int index)
    {
        index = -1;
        if (this.Close.Contains(point))
        {
            return ChestTarget.Close;
        }

        if (this.TakeAll.Contains(point))
        {
            return ChestTarget.TakeAll;
        }

        if (this.StoreMatching.Contains(point))
        {
            return ChestTarget.StoreMatching;
        }

        if (this.Slots.TryHit(point, out index))
        {
            return ChestTarget.ChestSlot;
        }

        return this.Bag.TryHit(point, out index) ? ChestTarget.BagSlot : ChestTarget.None;
    }
}
