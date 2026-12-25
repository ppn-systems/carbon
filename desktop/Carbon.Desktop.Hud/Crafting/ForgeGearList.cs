// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The left side of the forge window: the items the shown tab can work on, one row each.</summary>
internal sealed class ForgeGearList
{
    private readonly List<ushort> _eligible = new(PlayerInventoryLayout.TotalCapacity);
    private readonly ScrollRange _range = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly CachedText[] _names = CachedText.CreateArray(MaxVisibleGearRows);
    private readonly CachedText[] _places = CachedText.CreateArray(MaxVisibleGearRows);
    private readonly CachedText _count = new();

    /// <summary>Gets the slots listed, in order.</summary>
    public List<ushort> Eligible => _eligible;

    /// <summary>Gets how far the list is scrolled.</summary>
    public ScrollRange Range => _range;

    public void Collect(ItemRules rules, ReadOnlySpan<ItemSlot> slots, ForgeTab tab)
    {
        ForgeEligibility.Collect(rules, slots, tab, _eligible);
        _range.Resize(_eligible.Count, MaxVisibleGearRows);
    }

    public void Top() => _ = _range.MoveTo(0);

    /// <summary>Gets the slot of the row under <paramref name="mouse"/>.</summary>
    public bool TryHit(Vector2 mouse, float ox, float oy, out int slot)
    {
        bool hit = this.Rows(ox, oy).TryHit(mouse, out int row);
        slot = hit ? _eligible[row] : -1;
        return hit;
    }

    /// <summary>Ends a drag of the scroll bar, for a new press.</summary>
    public void ReleaseScrollBar() => _scrollBar.Release();

    public bool HandleScrollBar(Vector2 mouse, float ox, float oy, bool pressed) =>
        (pressed || _scrollBar.IsDragging) && _scrollBar.HandlePointer(GetScrollTrackRect(ox, oy), _range, mouse, pressed, down: true);

    public void CollectFocus(HudFocusTargets targets, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        UiRowList rows = this.Rows(ox, oy);
        for (int i = _range.First; i < _range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF rect))
            {
                targets.Add(rect);
            }
        }

        ScrollBarFocus.AddPages(targets, GetScrollTrackRect(ox, oy), _range);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView world, ReadOnlySpan<ItemSlot> slots, int chosen, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(world);
        UiSurface.DrawCard(spriteBatch, skin, GetListCardRect(ox, oy));
        UiRowList rows = this.Rows(ox, oy);
        for (int i = _range.First; i < _range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF row))
            {
                int slot = _eligible[i];
                ItemRow.Draw(spriteBatch, skin, in row, ItemCellState.Of(world.Items.Rules, in slots[slot]), mouse is { } m && row.Contains(m), slot == chosen);
            }
        }

        _scrollBar.Draw(spriteBatch, skin, GetScrollTrackRect(ox, oy), _range, mouse, pointerDown);
    }

    public void DrawGeometry(GeometryBatch batch, IWorldInventoryView world, IVectorArtLibrary? art, ReadOnlySpan<ItemSlot> slots, float ox, float oy, float time, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(world);
        UiRowList rows = this.Rows(ox, oy);
        for (int i = _range.First; i < _range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF row))
            {
                ItemRow.DrawIcon(batch, art, in row, ItemCellState.Of(world.Items.Rules, in slots[_eligible[i]]), time, quality);
            }
        }
    }

    /// <summary>Writes the cells' numbers, which have a font of their own: the window writes every list's before its words.</summary>
    public void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldInventoryView world, ReadOnlySpan<ItemSlot> slots, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(world);
        UiRowList rows = this.Rows(ox, oy);
        for (int i = _range.First; i < _range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF row))
            {
                ItemCell.DrawText(spriteBatch, skin, fonts, ItemRow.CellRect(in row), ItemCellState.Of(world.Items.Rules, in slots[_eligible[i]]));
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldInventoryView world, ReadOnlySpan<ItemSlot> slots, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        UiRowList rows = this.Rows(ox, oy);
        for (int i = _range.First; i < _range.First + rows.Drawn; i++)
        {
            if (!rows.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            int shown = i - _range.First;
            int slot = _eligible[i];
            ItemCellState state = ItemCellState.Of(world.Items.Rules, in slots[slot]);
            string name = world.Items.GetDisplayName(slots[slot].ItemId);
            if (state.Level > 0)
            {
                name = _names[shown].Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", state.Level));
            }

            ItemRow.DrawText(spriteBatch, skin, fonts, in row, state, name, this.Place(shown, slot), cellText: false);
        }

        RectangleF count = GetListCountRect(ox, oy);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            fonts.Ui,
            _count.Format(_eligible.Count == 1 ? "forge.gear_count.one" : "forge.gear_count.other", new TextArg("count", _eligible.Count)),
            in count,
            count.Width - UiMetrics.Space4,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }

    /// <summary>Gets the listed item under <paramref name="mouse"/>, for its card.</summary>
    public bool TryGetHovered(Vector2 mouse, ReadOnlySpan<ItemSlot> slots, float ox, float oy, out ItemSlot item, out RectangleF anchor)
    {
        UiRowList rows = this.Rows(ox, oy);
        if (rows.TryHit(mouse, out int row) && rows.TryGetRect(row, out anchor))
        {
            item = slots[_eligible[row]];
            return true;
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }

    private UiRowList Rows(float ox, float oy) => new(GetListBounds(ox, oy), ItemRow.Height, ItemRow.Pitch, _range);

    private string Place(int shown, int slot) =>
        slot >= PlayerInventoryLayout.BagLimit ? GameText.Get("forge.tag.equipped")
        : slot < PlayerInventoryLayout.HotbarCount ? _places[shown].Format("forge.tag.slot", new TextArg("slot", slot + 1))
        : GameText.Get("forge.tag.bag");
}
