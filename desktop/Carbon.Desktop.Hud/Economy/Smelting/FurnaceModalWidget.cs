// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Economy.Smelting;

/// <summary>
/// Draws the furnace window (ADR-053) from the server's last <see cref="FurnaceView"/>: the ore over the fuel, the pixel
/// flame and the gauge of the smelt between them, one line that says how long it takes or why nothing burns, the ingots and
/// the bag to load from.
/// </summary>
internal sealed class FurnaceModalWidget
{
    private readonly IWorldInventoryView _inventory;

    internal FurnaceModalWidget(IWorldInventoryView inventory) => _inventory = inventory;

    private static readonly ColorRgba s_glow = new(249, 115, 22, 70);
    private static readonly ColorRgba s_gaugeFill = new(245, 158, 11, 255);

    private readonly CachedText _timeLeft = new();
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly ItemCellState[] _bagCells = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private ItemCellState _input;
    private ItemCellState _fuel;
    private ItemCellState _output;

    public void Render(in HudWindowFrame f, FurnaceView furnace, int dragSlot, DateTimeOffset now, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        FurnaceLayout layout = FurnaceLayout.For(f.ViewportWidth, f.ViewportHeight);
        this.Read(_inventory, layout, furnace, dragSlot, f.Mouse);
        SmeltingTable table = _inventory.Items.Rules.RecipeCatalog.Smelting;
        RectangleF close = layout.Close;
        RectangleF input = layout.Input;
        RectangleF fuel = layout.Fuel;
        RectangleF output = layout.Output;
        RectangleF gauge = layout.Gauge;
        float share = FurnaceReadout.FlameShare(furnace, table, now);

        f.DrawScrim(UiPalette.Scrim.A);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(in close, f.Mouse, pointerDown));
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Card);
        ItemCell.Draw(f.SpriteBatch, f.Skin, in input, in _input);
        ItemCell.Draw(f.SpriteBatch, f.Skin, in fuel, in _fuel);
        ItemCell.Draw(f.SpriteBatch, f.Skin, in output, in _output);
        UiGauge.Draw(f.SpriteBatch, f.Skin, in gauge, furnace.ProgressAt(now), s_gaugeFill);
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bagCells);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        RectangleF flame = layout.Flame;
        if (furnace.IsLit)
        {
            f.Geometry.FillRadialGradient(new Vector2(flame.X + (flame.Width * 0.5f), flame.Y + (flame.Height * 0.5f)), 44f, s_glow, s_glow with { A = 0 });
        }

        FurnaceFlame.Draw(f.Geometry, in flame, furnace.IsLit ? Math.Max(share, 1f / 9f) : share, furnace.IsLit || share > 0f);
        ItemCell.DrawIcon(f.Geometry, f.Art, in input, in _input, f.AnimTime, f.Quality);
        ItemCell.DrawIcon(f.Geometry, f.Art, in fuel, in _fuel, f.AnimTime, f.Quality);
        ItemCell.DrawIcon(f.Geometry, f.Art, in output, in _output, f.AnimTime, f.Quality);
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bagCells, f.AnimTime, f.Quality);
        if (f.Mouse is { } held && (uint)dragSlot < (uint)_bag.Length)
        {
            DragGhost.DrawIcon(f.Geometry, f.Art, ItemCellState.Of(_inventory.Items.Rules, in _bag[dragSlot]), held, f.AnimTime, f.Quality);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, layout, furnace, table, dragSlot, now);
        f.SpriteBatch.End();
    }

    /// <summary>
    /// Finds what the item card shows under <paramref name="mouse"/>: a bag item, or what lies in a cell of the furnace.
    /// </summary>
    public bool TryGetHovered(Vector2 mouse, FurnaceView furnace, IWorldInventoryView inventory, int viewportWidth, int viewportHeight,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        ArgumentNullException.ThrowIfNull(inventory);
        FurnaceLayout layout = FurnaceLayout.For(viewportWidth, viewportHeight);
        bagSlot = -1;
        item = ItemSlot.Empty;
        anchor = default;
        switch (layout.HitTest(mouse, out int index))
        {
            case FurnaceTarget.Input when furnace.InputCount > 0:
                item = new ItemSlot(furnace.InputItemId, furnace.InputCount);
                anchor = layout.Input;
                break;
            case FurnaceTarget.Fuel when furnace.FuelCount > 0:
                item = new ItemSlot(furnace.FuelItemId, furnace.FuelCount);
                anchor = layout.Fuel;
                break;
            case FurnaceTarget.Output when furnace.OutputCount > 0:
                item = new ItemSlot(furnace.OutputItemId, furnace.OutputCount);
                anchor = layout.Output;
                break;
            case FurnaceTarget.Bag:
                inventory.CopyInventorySlots(_bag);
                item = _bag[index];
                anchor = layout.BagRect(index);
                bagSlot = index;
                break;
            case FurnaceTarget.None or FurnaceTarget.Close or FurnaceTarget.Input or FurnaceTarget.Fuel or FurnaceTarget.Output:
            default:
                break;
        }

        return !item.IsEmpty;
    }

    private void Read(IWorldInventoryView inventory, FurnaceLayout layout, FurnaceView furnace, int dragSlot, Vector2? mouse)
    {
        inventory.CopyInventorySlots(_bag);
        ItemRules rules = inventory.Items.Rules;
        SmeltingTable table = rules.RecipeCatalog.Smelting;
        bool dragging = dragSlot >= 0;
        _input = Slot(rules, furnace.InputItemId, furnace.InputCount, layout.Input, mouse, dragging);
        _fuel = Slot(rules, furnace.FuelItemId, furnace.FuelCount, layout.Fuel, mouse, dragging);
        _output = Slot(rules, furnace.OutputItemId, furnace.OutputCount, layout.Output, mouse, dragging: false);
        for (int i = 0; i < _bagCells.Length; i++)
        {
            ItemSlot slot = _bag[i];
            ItemCellState cell = i == dragSlot ? ItemCellState.Carried : ItemCellState.Of(rules, in slot);
            _bagCells[i] = cell with
            {
                Hover = !slot.IsEmpty && mouse is { } point && layout.BagRect(i).Contains(point),
                Refused = !slot.IsEmpty && !table.TryGetByInput(slot.ItemId, out _) && !table.AcceptsAsFuel(slot.ItemId),
            };
        }
    }

    // A cell of the furnace under a carried stack is ringed, so the target is not told by the fill alone.
    private static ItemCellState Slot(ItemRules rules, ushort itemId, ushort count, in RectangleF rect, Vector2? mouse, bool dragging)
    {
        bool hover = mouse is { } point && rect.Contains(point);
        return ItemCellState.OfStack(rules, count == 0 ? 0U : itemId, count) with { Hover = hover, Chosen = hover && dragging };
    }

    private void DrawText(in HudWindowFrame f, FurnaceLayout layout, FurnaceView furnace, SmeltingTable table, int dragSlot, DateTimeOffset now)
    {
        float titleLeft = layout.Window.X + UiMetrics.WindowInset;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("structure.furnace"), titleLeft, layout.Window.Y, layout.Close.X - titleLeft);

        RectangleF input = layout.Input;
        RectangleF fuel = layout.Fuel;
        RectangleF output = layout.Output;
        this.DrawCaption(in f, "furnace.slot.ore", in input);
        this.DrawCaption(in f, "furnace.slot.fuel", in fuel);
        this.DrawCaption(in f, "furnace.slot.output", in output);
        ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in input, in _input);
        ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in fuel, in _fuel);
        ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in output, in _output);

        int seconds = FurnaceReadout.SecondsLeft(furnace, now);
        string? status = seconds >= 0
            ? _timeLeft.Format("furnace.time_left", new TextArg("seconds", seconds))
            : FurnaceReadout.StoppedKey(furnace, table) is string stopped ? GameText.Get(stopped) : null;
        if (status is not null)
        {
            UiText.DrawCenteredText(
                f.SpriteBatch, f.Font, status, layout.Status, seconds >= 0 ? UiPalette.TextPrimary : UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bagCells, _bag);
        if (f.Mouse is not { } mouse)
        {
            return;
        }

        if ((uint)dragSlot < (uint)_bag.Length)
        {
            DragGhost.DrawText(f.SpriteBatch, f.Fonts.NumericCaption, _bag[dragSlot].Quantity, mouse);
        }
        else if ((input.Contains(mouse) && furnace.InputCount == 0) || (fuel.Contains(mouse) && furnace.FuelCount == 0))
        {
            // An empty cell says what belongs in it.
            TextTip.Draw(
                f.SpriteBatch, f.Skin, f.Font, GameText.Get("furnace.accepts"), input.Contains(mouse) ? input : fuel, f.ViewportWidth, f.ViewportHeight);
        }
    }

    private void DrawCaption(in HudWindowFrame f, string key, in RectangleF cell) =>
        UiText.DrawCenteredText(
            f.SpriteBatch, f.Font, GameText.Get(key), FurnaceLayout.CaptionOver(in cell), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
}
