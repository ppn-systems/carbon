// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>The guild vault window (ADR-085): draws the level card, the rooms or the log, and the bag in three passes.</summary>
internal sealed class GuildVaultModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal GuildVaultModalWidget(IWorldInventoryView inventory) => _inventory = inventory;

    private readonly GuildVaultLevelCard _level = new();
    private readonly GuildVaultRoomsCard _rooms = new();
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];

    public void Render(in HudWindowFrame f, GuildVaultContents vault, GuildVaultViewState view, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(view);
        GuildVaultLayout layout = GuildVaultLayout.For(f.ViewportWidth, f.ViewportHeight);
        _inventory.CopyInventorySlots(_slots);
        view.Labels.Refresh(vault, view.ConfirmDonate, _inventory, f.Font, layout.LogRow(0).Width);
        view.LogRange.Resize(view.Labels.Log.Length, GuildVaultLayout.LogRows);
        _ = view.LogRange.MoveTo(view.LogScroll);
        this.ReadBag(_inventory.Items.Rules, view, layout, f.Mouse);
        _rooms.Read(_inventory.Items.Rules, vault, view, in layout, f.Mouse);
        ItemSlot held = Held(vault, view, _slots);

        f.DrawScrim(UiPalette.Scrim.A);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(layout.Close, f.Mouse, pointerDown));
        _level.DrawSkin(in f, in layout, vault, view, pointerDown);
        _rooms.DrawSkin(in f, in layout, view);
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bag);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        _rooms.DrawIcons(in f, in layout, view);
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bag, f.AnimTime, f.Quality);
        if (f.Mouse is { } at && !held.IsEmpty)
        {
            DragGhost.DrawIcon(f.Geometry, f.Art, ItemCellState.Of(_inventory.Items.Rules, in held), at, f.AnimTime, f.Quality);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, view.Labels.Title, layout.Window.X + UiMetrics.WindowInset + UiMetrics.Space1, layout.Window.Y, layout.Close.X - layout.Window.X - 32f);
        _level.DrawText(in f, in layout, vault, view, pointerDown);
        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, _slots.AsSpan(0, _bag.Length));
        _rooms.DrawText(in f, in layout, vault, view);
        if (f.Mouse is { } pointer && !held.IsEmpty)
        {
            DragGhost.DrawText(f.SpriteBatch, f.Fonts.NumericCaption, held.Quantity, pointer);
        }

        f.SpriteBatch.End();
    }

    /// <summary>Finds the vault or bag item under <paramref name="mouse"/> on the rooms tab.</summary>
    public static bool TryGetHovered(
        Vector2 mouse, GuildVaultContents vault, IWorldInventoryView inventory, int viewportWidth, int viewportHeight,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        GuildVaultLayout layout = GuildVaultLayout.For(viewportWidth, viewportHeight);
        bagSlot = -1;
        item = ItemSlot.Empty;
        anchor = default;
        if (layout.Rooms.TryHit(mouse, out int room))
        {
            if (room < vault.SlotCount && room < vault.Slots.Length)
            {
                item = vault.Slots[room];
                anchor = layout.Rooms.SlotRect(room);
            }
        }
        else if (layout.Bag.TryHit(mouse, out int slot))
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(bag);
            item = bag[slot];
            bagSlot = slot;
            anchor = layout.Bag.SlotRect(slot);
        }

        return !item.IsEmpty;
    }

    private static ItemSlot Held(GuildVaultContents vault, GuildVaultViewState view, ReadOnlySpan<ItemSlot> bag) =>
        view.DragBagSlot >= 0 && view.DragBagSlot < bag.Length ? bag[view.DragBagSlot]
        : view.DragVaultSlot >= 0 && view.DragVaultSlot < vault.Slots.Length ? vault.Slots[view.DragVaultSlot]
        : ItemSlot.Empty;

    private void ReadBag(ItemRules rules, GuildVaultViewState view, GuildVaultLayout layout, Vector2? mouse)
    {
        for (int i = 0; i < _bag.Length; i++)
        {
            _bag[i] = i == view.DragBagSlot
                ? ItemCellState.Carried
                : ItemCellState.Of(rules, in _slots[i]) with { Hover = !_slots[i].IsEmpty && mouse is { } point && layout.Bag.SlotRect(i).Contains(point) };
        }
    }
}
