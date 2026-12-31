// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>
/// A row of item rewards as cells with their card, filled anew each frame. It knows how the cells look and where they are
/// hit; the window says what they hold.
/// </summary>
internal sealed class RewardCells
{
    private readonly IWorldInventoryView _inventory;

    internal RewardCells(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _inventory = inventory;
        _card = cards.Card();
    }

    public const int Capacity = 4;

    private readonly (uint Id, int Count)[] _items = new (uint, int)[Capacity];
    private readonly ItemCardPopup _card;
    private RectangleF _line;
    private ItemCellSize _size;

    public int Count { get; private set; }

    /// <summary>Gets where what follows the cells starts.</summary>
    public float End => this.Count == 0 ? _line.X : this.CellRect(this.Count - 1).Right;

    /// <summary>Starts over on a line; the cells sit in its middle.</summary>
    public void Begin(in RectangleF line, ItemCellSize size)
    {
        _line = line;
        _size = size;
        this.Count = 0;
    }

    /// <summary>Adds a stack; an item id of 0 is not a reward.</summary>
    public void Add(uint itemId, int count)
    {
        if (itemId != 0U && count > 0 && this.Count < Capacity)
        {
            _items[this.Count++] = (itemId, count);
        }
    }

    public RectangleF CellRect(int index)
    {
        float side = ItemCell.Side(_size);
        return new RectangleF(_line.X + (index * (side + ItemCell.Gap)), _line.Y + ((_line.Height - side) * 0.5f), side, side);
    }

    public void DrawSkin(in HudWindowFrame f)
    {
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF cell = this.CellRect(i);
            ItemCell.Draw(f.SpriteBatch, f.Skin, in cell, this.State(i) with { Hover = Hovered(in cell, f.Mouse) });
        }
    }

    public void DrawGeometry(in HudWindowFrame f, ThingSwell? swell = null)
    {
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF cell = this.CellRect(i);
            float scale = swell is { } moment ? moment.ScaleOf(i, f.AnimTime) : 1f;
            ItemCell.DrawIcon(f.Geometry, f.Art, in cell, this.State(i), f.AnimTime, f.Quality, scale);
        }
    }

    public void DrawText(in HudWindowFrame f)
    {
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF cell = this.CellRect(i);
            ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in cell, this.State(i));
        }
    }

    /// <summary>Draws the card of the cell under the pointer and returns whether there is one.</summary>
    public bool DrawCard(in HudWindowFrame f)
    {
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF cell = this.CellRect(i);
            if (Hovered(in cell, f.Mouse))
            {
                ItemSlot slot = new(_items[i].Id, _items[i].Count);
                _card.Render(f.CardSurface, in slot, in cell);
                return true;
            }
        }

        return false;
    }

    public void HideCard() => _card.Hide();

    private static bool Hovered(in RectangleF cell, Vector2? mouse) => mouse is { } point && cell.Contains(point);

    private ItemCellState State(int index) => ItemCellState.OfStack(_inventory.Items.Rules, _items[index].Id, _items[index].Count);
}
