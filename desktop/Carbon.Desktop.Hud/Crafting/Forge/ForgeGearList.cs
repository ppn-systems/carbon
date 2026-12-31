// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>The left side of the forge window: the items the shown tab can work on, a grid of cells scrolled by whole rows.</summary>
internal sealed class ForgeGearList
{
    private readonly List<ushort> _eligible = new(PlayerInventoryLayout.TotalCapacity);
    private readonly ScrollRange _range = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly CachedText _count = new();

    /// <summary>Gets the slots listed, in order.</summary>
    public List<ushort> Eligible => _eligible;

    /// <summary>Gets how many rows are scrolled past.</summary>
    public ScrollRange Range => _range;

    private int FirstShown => _range.First * GearColumns;

    private int Shown => Math.Max(0, Math.Min(_eligible.Count - this.FirstShown, GearColumns * GearRows));

    public void Collect(ItemRules rules, ReadOnlySpan<ItemSlot> slots, ForgeTab tab)
    {
        ForgeEligibility.Collect(rules, slots, tab, _eligible);
        _range.Resize((_eligible.Count + GearColumns - 1) / GearColumns, GearRows);
    }

    public void Top() => _ = _range.MoveTo(0);

    /// <summary>Gets the slot of the cell under <paramref name="mouse"/>.</summary>
    public bool TryHit(Vector2 mouse, float ox, float oy, out int slot)
    {
        for (int i = 0; i < this.Shown; i++)
        {
            if (GetGearCellRect(ox, oy, i).Contains(mouse))
            {
                slot = _eligible[this.FirstShown + i];
                return true;
            }
        }

        slot = -1;
        return false;
    }

    /// <summary>Ends a drag of the scroll bar, for a new press.</summary>
    public void ReleaseScrollBar() => _scrollBar.Release();

    public bool HandleScrollBar(Vector2 mouse, float ox, float oy, bool pressed) =>
        (pressed || _scrollBar.IsDragging) && _scrollBar.HandlePointer(GetScrollTrackRect(ox, oy), _range, mouse, pressed, down: true);

    public void CollectFocus(HudFocusTargets targets, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        for (int i = 0; i < this.Shown; i++)
        {
            targets.Add(GetGearCellRect(ox, oy, i));
        }

        ScrollBarFocus.AddPages(targets, GetScrollTrackRect(ox, oy), _range);
    }

    public void DrawSkin(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, GetListCardRect(forge.Ox, forge.Oy));
        for (int i = 0; i < this.Shown; i++)
        {
            RectangleF cell = GetGearCellRect(forge.Ox, forge.Oy, i);
            ItemCellState state = this.State(in forge, i) with
            {
                Hover = frame.Window.Mouse is { } m && cell.Contains(m),
                Chosen = _eligible[this.FirstShown + i] == forge.Slot,
            };
            ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
        }

        _scrollBar.Draw(frame.Window.SpriteBatch, frame.Window.Skin, GetScrollTrackRect(forge.Ox, forge.Oy), _range, frame.Window.Mouse, frame.PointerDown);
    }

    public void DrawGeometry(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < this.Shown; i++)
        {
            ItemCell.DrawIcon(
                frame.Window.Geometry, frame.Window.Art, GetGearCellRect(forge.Ox, forge.Oy, i), this.State(in forge, i), frame.Window.AnimTime, frame.Sheen);
        }
    }

    /// <summary>Writes the cells' numbers, which have a font of their own: the window writes them before its words.</summary>
    public void DrawCellText(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < this.Shown; i++)
        {
            ItemCell.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, frame.Window.Fonts, GetGearCellRect(forge.Ox, forge.Oy, i), this.State(in forge, i));
        }
    }

    public void DrawText(in ForgeFrame frame)
    {
        RectangleF count = GetListCountRect(frame.Forge.Ox, frame.Forge.Oy);
        UiText.DrawCenteredTruncatedText(
            frame.Window.SpriteBatch,
            frame.Window.Font,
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
        for (int i = 0; i < this.Shown; i++)
        {
            anchor = GetGearCellRect(ox, oy, i);
            if (anchor.Contains(mouse))
            {
                item = slots[_eligible[this.FirstShown + i]];
                return true;
            }
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }

    private ItemCellState State(in ForgeContext forge, int shown) => ItemCellState.Of(forge.Rules, in forge.Slots[_eligible[this.FirstShown + shown]]);
}
