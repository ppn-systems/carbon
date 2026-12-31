// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>Draws the storage chest window (ADR-072) from the server's latest <see cref="ChestView"/> and the local bag.</summary>
internal sealed class ChestModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal ChestModalWidget(IWorldInventoryView inventory) => _inventory = inventory;

    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly ItemCellState[] _rooms = new ItemCellState[ChestLayout.DoubleChestSlots];
    private readonly ItemCellState[] _bagCells = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private ItemCellState _carried;

    public void Render(in HudWindowFrame f, ChestView chest, int dragBagSlot, int dragChestSlot, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(chest);
        ChestLayout layout = ChestLayout.For(f.ViewportWidth, f.ViewportHeight, chest.Capacity);
        this.Read(_inventory, layout, chest, dragBagSlot, dragChestSlot, f.Mouse);
        Span<ItemCellState> rooms = _rooms.AsSpan(0, layout.Rooms);
        RectangleF close = layout.Close;
        RectangleF takeAll = layout.TakeAll;
        RectangleF store = layout.StoreMatching;
        UiButtonState takeState = UiButton.Resolve(in takeAll, f.Mouse, pointerDown);
        UiButtonState storeState = UiButton.Resolve(in store, f.Mouse, pointerDown);

        f.DrawScrim(UiPalette.Scrim.A);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(in close, f.Mouse, pointerDown));
        UiButton.Draw(f.SpriteBatch, f.Skin, in takeAll, UiButtonKind.Secondary, takeState);
        UiButton.Draw(f.SpriteBatch, f.Skin, in store, UiButtonKind.Secondary, storeState);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.ChestCard);
        layout.Slots.Draw(f.SpriteBatch, f.Skin, rooms);
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bagCells);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        layout.Slots.DrawIcons(f.Geometry, f.Art, rooms, f.AnimTime, f.Quality);
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bagCells, f.AnimTime, f.Quality);
        if (f.Mouse is { } held)
        {
            DragGhost.DrawIcon(f.Geometry, f.Art, in _carried, held, f.AnimTime, f.Quality);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, layout, chest, takeState, storeState);
        f.SpriteBatch.End();
    }

    /// <summary>Finds the chest or bag item under <paramref name="mouse"/>.</summary>
    public bool TryGetHovered(Vector2 mouse, ChestView chest, IWorldInventoryView inventory, int viewportWidth, int viewportHeight,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        ArgumentNullException.ThrowIfNull(chest);
        ArgumentNullException.ThrowIfNull(inventory);
        bagSlot = -1;
        item = ItemSlot.Empty;
        anchor = default;
        ChestLayout layout = ChestLayout.For(viewportWidth, viewportHeight, chest.Capacity);
        ChestTarget target = layout.HitTest(mouse, out int index);
        if (target == ChestTarget.ChestSlot && index < chest.Slots.Length)
        {
            item = chest.Slots[index];
            anchor = layout.SlotRect(index);
        }
        else if (target == ChestTarget.BagSlot)
        {
            inventory.CopyInventorySlots(_bag);
            item = _bag[index];
            bagSlot = index;
            anchor = layout.BagRect(index);
        }

        return !item.IsEmpty;
    }

    // The facts of every cell, read once for the three passes.
    private void Read(IWorldInventoryView inventory, ChestLayout layout, ChestView chest, int dragBagSlot, int dragChestSlot, Vector2? mouse)
    {
        inventory.CopyInventorySlots(_bag);
        for (int i = 0; i < layout.Rooms; i++)
        {
            ItemSlot slot = i < chest.Slots.Length ? chest.Slots[i] : ItemSlot.Empty;
            _rooms[i] = Cell(inventory, in slot, layout.SlotRect(i), mouse, i == dragChestSlot, dragBagSlot >= 0);
        }

        for (int i = 0; i < _bagCells.Length; i++)
        {
            _bagCells[i] = Cell(inventory, in _bag[i], layout.BagRect(i), mouse, i == dragBagSlot, dragChestSlot >= 0);
        }

        ItemSlot carried = (uint)dragBagSlot < (uint)_bag.Length ? _bag[dragBagSlot]
            : (uint)dragChestSlot < (uint)chest.Slots.Length ? chest.Slots[dragChestSlot]
            : ItemSlot.Empty;
        _carried = ItemCellState.Of(inventory.Items.Rules, in carried);
    }

    // A cell answers the pointer when a press or a drop on it would do something.
    private static ItemCellState Cell(IWorldInventoryView inventory, in ItemSlot slot, in RectangleF rect, Vector2? mouse, bool carried, bool receiving)
    {
        ItemCellState cell = carried ? ItemCellState.Carried : ItemCellState.Of(inventory.Items.Rules, in slot);
        return cell with { Hover = mouse is { } point && rect.Contains(point) && (!slot.IsEmpty || receiving) };
    }

    private void DrawText(in HudWindowFrame f, ChestLayout layout, ChestView chest, UiButtonState takeState, UiButtonState storeState)
    {
        RectangleF takeAll = layout.TakeAll;
        RectangleF store = layout.StoreMatching;
        UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("chest.take_all"), in takeAll, takeState);
        UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("chest.store_matching"), in store, storeState);
        float titleLeft = layout.Window.X + UiMetrics.WindowInset;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("chest.title"), titleLeft, layout.Window.Y, takeAll.X - titleLeft - UiMetrics.Space2);

        int used = 0;
        for (int i = 0; i < chest.Slots.Length && i < layout.Rooms; i++)
        {
            used += chest.Slots[i].IsEmpty ? 0 : 1;
        }

        Span<char> fill = stackalloc char[16];
        CaptionLine.Draw(
            f.SpriteBatch,
            f.Font,
            new RectangleF(layout.Slots.Origin.X, layout.ChestCard.Y + UiMetrics.CardInset, layout.Slots.Width, CaptionLine.Height),
            GameText.Get(chest.IsDouble ? "chest.double_title" : "structure.wood_chest"),
            CaptionLine.Fill(fill, used, layout.Rooms));

        layout.Slots.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _rooms.AsSpan(0, layout.Rooms));
        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bagCells, _bag);
        if (f.Mouse is { } held && !_carried.Empty)
        {
            DragGhost.DrawText(f.SpriteBatch, f.Fonts.NumericCaption, _carried.Amount, held);
        }
    }
}
