// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>The damaged gear at the left of the repair window: one item row each, with how worn it is.</summary>
internal sealed class RepairList
{
    private const float GaugeRoom = 80f;

    private readonly CachedText[] _places = CachedText.CreateArray(RepairLayout.MaxRows);
    private readonly CachedLabel<(string Tag, long Durability, long Max, int Language)>[] _seconds = CachedLabel<(string Tag, long Durability, long Max, int Language)>.Rows(RepairLayout.MaxRows);
    private readonly CachedText _count = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        RepairWindowState state,
        ReadOnlySpan<ItemSlot> slots,
        int chosen,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(state);
        UiSurface.DrawCard(spriteBatch, skin, RepairLayout.ListCard(ox, oy));
        for (int i = 0; TryGet(state, i, out ushort slot); i++)
        {
            RectangleF row = RepairLayout.ItemRowRect(ox, oy, i);
            ItemRow.Draw(spriteBatch, skin, in row, State(inventory, slots[slot]), mouse is { } m && row.Contains(m), slot == chosen);
            if (ItemWear.Of(inventory.Items.Rules, in slots[slot]) is { } wear)
            {
                UiGauge.Draw(spriteBatch, skin, RepairLayout.RowGauge(in row), wear.Share, wear.Color);
            }
        }

        state.ScrollBar.Draw(spriteBatch, skin, RepairLayout.ScrollTrack(ox, oy), state.Range, mouse, pointerDown);
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        RepairWindowState state,
        ReadOnlySpan<ItemSlot> slots,
        float ox,
        float oy,
        float time,
        GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; TryGet(state, i, out ushort slot); i++)
        {
            RectangleF row = RepairLayout.ItemRowRect(ox, oy, i);
            ItemRow.DrawIcon(batch, art, in row, State(inventory, slots[slot]), time, quality);
        }
    }

    /// <summary>Writes the cells' numbers, which have a font of their own: the window writes them before its words.</summary>
    public static void DrawCellText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        RepairWindowState state,
        ReadOnlySpan<ItemSlot> slots,
        float ox,
        float oy)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; TryGet(state, i, out ushort slot); i++)
        {
            RectangleF row = RepairLayout.ItemRowRect(ox, oy, i);
            ItemCell.DrawText(spriteBatch, skin, fonts, ItemRow.CellRect(in row), State(inventory, slots[slot]));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        RepairWindowState state,
        ReadOnlySpan<ItemSlot> slots,
        float ox,
        float oy)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; TryGet(state, i, out ushort slot); i++)
        {
            ItemSlot item = slots[slot];
            RectangleF row = RepairLayout.ItemRowRect(ox, oy, i);
            string tag = slot >= PlayerInventoryLayout.BagLimit ? GameText.Get("repair.tag.equipped")
                : slot < PlayerInventoryLayout.HotbarCount ? _places[i].Format("repair.tag.slot", new TextArg("slot", slot + 1))
                : GameText.Get("repair.tag.bag");
            // The effective maximum as the synced repair table quotes it, enhancement included.
            long max = inventory.Items.Rules.Repair.TryQuote(in item, 1, RepairVenue.Station, out RepairQuote quote) == RepairError.None
                ? (long)MathF.Round(quote.MaxDurability)
                : 0L;
            string second = _seconds[i].Get(
                (tag, (long)MathF.Round(item.Durability), max, GameText.Current.Version),
                static k => $"{k.Tag}  {GameText.Numbers.Quantity(k.Durability)}/{GameText.Numbers.Quantity(k.Max)}");
            ItemRow.DrawText(spriteBatch, skin, fonts, in row, State(inventory, item), inventory.Items.GetDisplayName(item.ItemId), second, GaugeRoom, cellText: false);
        }

        RectangleF count = RepairLayout.ListCount(ox, oy);
        UiText.DrawCenteredTruncatedText(
            spriteBatch,
            fonts.Ui,
            state.Damaged.Count == 0 ? GameText.Get("repair.none_damaged") : _count.Format("repair.list_count", new TextArg("count", state.Damaged.Count)),
            in count,
            count.Width - UiMetrics.Space4,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }

    // The gauge at the right of the row says how worn it is, so the cell does not say it again.
    private static ItemCellState State(IWorldInventoryView inventory, in ItemSlot item) =>
        ItemCellState.Of(inventory.Items.Rules, in item) with { Wear = null };

    private static bool TryGet(RepairWindowState state, int row, out ushort slot)
    {
        int index = state.Range.First + row;
        bool shown = row < RepairLayout.MaxRows && index < state.Damaged.Count;
        slot = shown ? state.Damaged[index] : (ushort)0;
        return shown;
    }
}
