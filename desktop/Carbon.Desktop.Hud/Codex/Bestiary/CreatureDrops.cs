// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex.Compendium;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>What the chosen creature drops, with the card of the one under the pointer. Unknown drops are three empty cells.</summary>
internal sealed class CreatureDrops
{
    // A fixed number, so the cells tell nothing about how many drops there are.
    private const int UnknownCells = 3;

    private readonly UiScrollBar _bar = new();
    private readonly ItemCardPopup _card;
    private int _shown = -1;
    private readonly IWorldInventoryView _inventory;
    private readonly ICodexSession _codex;

    public CreatureDrops(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex)
    {
        _card = new ItemCardPopup(combat, inventory, comparesHeld: false);
        _inventory = inventory;
        _codex = codex;
    }

    /// <summary>Sizes the drop scroll; another creature's drops start at their top.</summary>
    public CodexCellGrid Fit(CodexBestiaryLayout layout, CodexModalState state, in CreatureStudy study)
    {
        CodexCellGrid grid = layout.Drops(study.Places, state.DropScroll);
        if (_shown != study.Monster.ArchetypeId)
        {
            _shown = study.Monster.ArchetypeId;
            _ = state.DropScroll.MoveTo(0);
        }

        grid.Fit(study.Drops(_codex).Length);
        return grid;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame, CodexCellGrid grid, in CreatureStudy study)
    {
        ReadOnlySpan<ushort> drops = study.Drops(_codex);
        for (int d = 0; !study.Knows.Drops && d < UnknownCells; d++)
        {
            RectangleF cell = Unknown(grid, d);
            ItemCell.Draw(spriteBatch, skin, in cell, new ItemCellState { Empty = true });
        }

        for (int d = 0; grid.TryGet(d, drops.Length, out int index, out RectangleF cell); d++)
        {
            ItemCell.Draw(spriteBatch, skin, in cell, this.State(in frame, drops[index], cell));
        }

        _bar.Draw(spriteBatch, skin, grid.Track, frame.State.DropScroll, frame.Mouse);
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame, CodexCellGrid grid, in CreatureStudy study)
    {
        ReadOnlySpan<ushort> drops = study.Drops(_codex);
        for (int d = 0; frame.Art is { } art && grid.TryGet(d, drops.Length, out int index, out RectangleF cell); d++)
        {
            ItemCell.DrawIcon(batch, art, in cell, this.State(in frame, drops[index], cell), frame.Time, frame.Quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame, CodexCellGrid grid, float captionY, in CreatureStudy study)
    {
        float left = grid.Bounds.X;
        CodexText.At(spriteBatch, frame.Font, GameText.Get("codex.drops_header"), left, captionY, grid.Bounds.Width, UiPalette.TextWarm);
        ReadOnlySpan<ushort> drops = study.Drops(_codex);
        for (int d = 0; !study.Knows.Drops && d < UnknownCells; d++)
        {
            RectangleF cell = Unknown(grid, d);
            CodexText.At(spriteBatch, frame.Font, "?", cell.X + 18f, cell.Y + 12f, 12f, UiPalette.TextMuted);
        }

        if (study.Knows.Drops && drops.Length == 0)
        {
            CodexText.At(spriteBatch, frame.Font, GameText.Get("codex.drops_none"), left, grid.Bounds.Y, grid.Bounds.Width, UiPalette.TextMuted);
        }

        for (int d = 0; grid.TryGet(d, drops.Length, out int index, out RectangleF cell); d++)
        {
            ItemCell.DrawText(spriteBatch, skin, frame.Fonts, in cell, this.State(in frame, drops[index], cell));
        }
    }

    public void DrawCard(in CodexFrame frame, CodexCellGrid grid, in CreatureStudy study)
    {
        ReadOnlySpan<ushort> drops = study.Drops(_codex);
        for (int d = 0; frame.Mouse is { } mouse && grid.TryGet(d, drops.Length, out int index, out RectangleF cell); d++)
        {
            if (cell.Contains(mouse))
            {
                ItemSlot item = CodexItemDetail.Sample(_inventory, drops[index]);
                _card.Render(frame.CardSurface, in item, in cell);
                return;
            }
        }

        _card.Hide();
    }

    public bool HandlePointer(CodexCellGrid grid, CodexModalState state, Vector2 point, bool pressed, bool down) =>
        _bar.HandlePointer(grid.Track, state.DropScroll, point, pressed, down);

    public bool HandleClick(Vector2 point, CodexCellGrid grid, CodexModalState state, in CreatureStudy study)
    {
        ReadOnlySpan<ushort> drops = study.Drops(_codex);
        if (!grid.TryHit(point, drops.Length, out int drop))
        {
            return false;
        }

        state.ShowItem(drops[drop]);
        return true;
    }

    public void CollectFocus(HudFocusTargets targets, CodexCellGrid grid, in CreatureStudy study)
    {
        int drops = study.Drops(_codex).Length;
        for (int d = 0; grid.TryGet(d, drops, out _, out RectangleF cell); d++)
        {
            targets.Add(cell);
        }
    }

    private static RectangleF Unknown(CodexCellGrid grid, int index) =>
        new(grid.Bounds.X + (index * (ItemCell.Medium + ItemCell.Gap)), grid.Bounds.Y, ItemCell.Medium, ItemCell.Medium);

    private ItemCellState State(in CodexFrame frame, uint itemId, in RectangleF cell) =>
        ItemCellState.OfStack(_inventory.Items.Rules, itemId) with { Hover = frame.Mouse is { } point && cell.Contains(point) };
}
