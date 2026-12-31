// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex.Compendium;

/// <summary>The compendium (ADR-079): every item of one kind as a grid of cells, and the chosen one beside it.</summary>
internal sealed class CodexCompendiumPage : ICodexPage
{
    private static readonly string[] s_filterKeys =
        ["codex.item_filter.all", "codex.item_filter.gear", "codex.item_filter.consumables", "codex.item_filter.materials"];

    private readonly List<ItemCatalogEntry> _items = new(256);
    private readonly UiScrollBar _bar = new();
    private readonly CodexItemDetail _detail = new();
    private readonly CodexItemUses _uses;
    private readonly CachedText _progressText = new();
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;
    private readonly ICodexSession _codex;

    public CodexCompendiumPage(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex)
    {
        _combat = combat;
        _inventory = inventory;
        _codex = codex;
        _uses = new CodexItemUses(combat, inventory, codex);
    }

    public ItemCardContent Detail => _detail.Content;

    public CodexItemUses Uses => _uses;

    /// <summary>The cell of an item: one never found is an empty box, which gives not even its rarity away.</summary>
    public static ItemCellState CellState(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, uint itemId) =>
        CodexDiscovery.Item(combat, codex, itemId) ? ItemCellState.OfStack(inventory.Items.Rules, itemId) : new ItemCellState { Empty = true };

    public void Prepare(in CodexFrame frame)
    {
        this.Rebuild(frame.Layout, frame.State);
        uint chosen = this.Chosen(frame.State);
        _detail.Prepare(_combat, _inventory, _codex, chosen);
        _uses.Prepare(chosen, frame.Layout, frame.State);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        for (int f = 0; f < CodexCompendiumLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.Draw(spriteBatch, skin, in chip, (int)frame.State.CompendiumFilter == f, frame.Mouse is { } m && chip.Contains(m));
        }

        uint chosen = this.Chosen(frame.State);
        for (int i = 0; this.TryGetCell(layout, frame.State, i, out ItemCatalogEntry item, out RectangleF cell); i++)
        {
            ItemCell.Draw(spriteBatch, skin, in cell, this.State(frame, item.Id, cell, chosen));
        }

        _bar.Draw(spriteBatch, skin, layout.Track, frame.State.CompendiumScroll, frame.Mouse);
        _detail.DrawSkin(spriteBatch, skin, in frame);
        _uses.DrawSkin(spriteBatch, skin, in frame);
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        for (int i = 0; this.TryGetCell(layout, frame.State, i, out ItemCatalogEntry item, out RectangleF cell); i++)
        {
            ItemCell.DrawIcon(batch, frame.Art, in cell, CellState(_combat, _inventory, _codex, item.Id), frame.Time, frame.Quality);
        }

        _detail.DrawGeometry(batch, in frame);
        _uses.DrawGeometry(batch, in frame);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        BitmapFont font = frame.Font;
        for (int f = 0; f < CodexCompendiumLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.DrawText(spriteBatch, font, GameText.Get(s_filterKeys[f]), in chip, (int)frame.State.CompendiumFilter == f);
        }

        int found = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            found += CodexDiscovery.Item(_combat, _codex, _items[i].Id) ? 1 : 0;
        }

        RectangleF pane = frame.Layout.LeftPane;
        CodexText.At(
            spriteBatch,
            font,
            _progressText.Format("codex.compendium_progress", new TextArg("count", found), new TextArg("total", _items.Count)),
            pane.X + UiMetrics.CardInset,
            layout.ProgressY,
            pane.Width - (UiMetrics.CardInset * 2f),
            UiPalette.TextMuted);

        uint chosen = this.Chosen(frame.State);
        for (int i = 0; this.TryGetCell(layout, frame.State, i, out ItemCatalogEntry item, out RectangleF cell); i++)
        {
            ItemCellState state = this.State(frame, item.Id, cell, chosen);
            if (state.Empty)
            {
                UiText.DrawCenteredTruncatedText(spriteBatch, font, "?", in cell, cell.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
            }
        }

        _detail.DrawText(spriteBatch, in frame);
        _uses.DrawText(spriteBatch, skin, in frame);
    }

    public void DrawOverlay(SpriteBatch spriteBatch, GeometryBatch geometryBatch, NineSliceUiSkin skin, in CodexFrame frame) =>
        _uses.DrawOverlay(in frame);

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexCompendiumLayout layout = new(modal);
        for (int f = 0; f < CodexCompendiumLayout.Filters; f++)
        {
            if (layout.FilterRect(f).Contains(point))
            {
                state.CompendiumFilter = (CodexCompendiumFilter)f;
                _ = state.CompendiumScroll.MoveTo(0);
                this.Rebuild(modal, state);
                state.SelectedCompendiumItemId = _items.Count > 0 ? (ushort)_items[0].Id : (ushort)0;
                return;
            }
        }

        this.Rebuild(modal, state);
        if (_bar.HandlePointer(layout.Track, state.CompendiumScroll, point, pressed: true, down: true))
        {
            return;
        }

        for (int i = 0; this.TryGetCell(layout, state, i, out ItemCatalogEntry item, out RectangleF cell); i++)
        {
            if (cell.Contains(point))
            {
                state.SelectedCompendiumItemId = (ushort)item.Id;
                return;
            }
        }

        _uses.Prepare(this.Chosen(state), in modal, state);
        _uses.HandleClick(point, in modal, state);
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout layout, CodexModalState state)
    {
        this.Rebuild(layout, state);
        _uses.Prepare(this.Chosen(state), in layout, state);

        // The wheel moves what it is over: the materials when they overflow, else the grid.
        if (new CodexCompendiumLayout(layout).UsesColumn.Contains(point) && _uses.Scrolls)
        {
            _uses.Scroll(rows);
        }
        else
        {
            _ = state.CompendiumScroll.Step(rows);
        }
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state)
    {
        _ = _bar.HandlePointer(new CodexCompendiumLayout(layout).Track, state.CompendiumScroll, point, pressed: false, down);
        _uses.Drag(point, down, in layout);
    }

    public void CollectFocus(HudFocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexCompendiumLayout layout = new(modal);
        this.Rebuild(modal, state);
        for (int f = 0; f < CodexCompendiumLayout.Filters; f++)
        {
            targets.Add(layout.FilterRect(f));
        }

        for (int i = 0; this.TryGetCell(layout, state, i, out _, out RectangleF cell); i++)
        {
            targets.Add(cell);
        }

        _uses.Prepare(this.Chosen(state), in modal, state);
        _uses.CollectFocus(targets, in modal);
    }

    internal static bool MatchesFilter(ItemCategory category, CodexCompendiumFilter filter) => filter switch
    {
        CodexCompendiumFilter.Gear => category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Tool or ItemCategory.Accessory,
        CodexCompendiumFilter.Consumables => category == ItemCategory.Consumable,
        CodexCompendiumFilter.Materials => category is ItemCategory.Resource or ItemCategory.Placeable or ItemCategory.Quest,
        CodexCompendiumFilter.All or _ => category != ItemCategory.None,
    };

    private ItemCellState State(in CodexFrame frame, uint itemId, in RectangleF cell, uint chosen) =>
        CellState(_combat, _inventory, _codex, itemId) with
        {
            Hover = frame.Mouse is { } m && cell.Contains(m),
            Chosen = itemId == chosen,
        };

    // The cell at a place of the grid as scrolled; false past the last one.
    private bool TryGetCell(CodexCompendiumLayout layout, CodexModalState state, int visible, out ItemCatalogEntry item, out RectangleF cell)
    {
        int index = (state.CompendiumScroll.First * CodexCompendiumLayout.Columns) + visible;
        if (visible >= state.CompendiumScroll.Visible * CodexCompendiumLayout.Columns || index >= _items.Count)
        {
            item = null!;
            cell = default;
            return false;
        }

        item = _items[index];
        cell = layout.CellRect(visible);
        return true;
    }

    private void Rebuild(in CodexModalLayout modal, CodexModalState state)
    {
        _items.Clear();
        ReadOnlySpan<ItemCatalogEntry> all = _inventory.Items.Rules.ItemCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Id is > 0U and <= ushort.MaxValue && MatchesFilter(all[i].Category, state.CompendiumFilter))
            {
                _items.Add(all[i]);
            }
        }

        state.CompendiumScroll.Resize(
            (_items.Count + CodexCompendiumLayout.Columns - 1) / CodexCompendiumLayout.Columns, new CodexCompendiumLayout(modal).VisibleRows);
        if (state.RevealChosenItem)
        {
            // An item opened from elsewhere is brought into view once.
            state.RevealChosenItem = false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Id == state.SelectedCompendiumItemId)
                {
                    _ = state.CompendiumScroll.Reveal(i / CodexCompendiumLayout.Columns);
                }
            }
        }
    }

    private uint Chosen(CodexModalState state)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Id == state.SelectedCompendiumItemId)
            {
                return _items[i].Id;
            }
        }

        return _items.Count > 0 ? _items[0].Id : 0U;
    }
}
