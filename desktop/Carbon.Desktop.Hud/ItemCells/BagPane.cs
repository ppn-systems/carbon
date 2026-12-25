// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>The card that holds the player's bag in a window: its caption line and <see cref="BagGrid"/>.</summary>
internal readonly record struct BagPane(Vector2 Origin, ItemCellSize Size)
{
    public BagGrid Grid => new(this.Origin + new Vector2(UiMetrics.CardInset), this.Size);

    public RectangleF Card
    {
        get
        {
            BagGrid grid = this.Grid;
            return new RectangleF(this.Origin.X, this.Origin.Y, grid.Width + (2f * UiMetrics.CardInset), grid.Height + (2f * UiMetrics.CardInset));
        }
    }

    public static float WidthOf(ItemCellSize size) => new BagPane(default, size).Card.Width;

    public static float HeightOf(ItemCellSize size) => new BagPane(default, size).Card.Height;

    public RectangleF SlotRect(int slot) => this.Grid.SlotRect(slot);

    public bool TryHit(Vector2 point, out int slot) => this.Grid.TryHit(point, out slot);

    /// <summary>Draws the card and the cells in a skin pass; <paramref name="cells"/> holds one state per bag slot.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<ItemCellState> cells)
    {
        BagGrid grid = this.Grid;
        UiSurface.DrawCard(spriteBatch, skin, this.Card);
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.Draw(spriteBatch, skin, grid.SlotRect(i), in cells[i]);
        }

        grid.Draw(spriteBatch, skin);
    }

    public void DrawIcons(GeometryBatch batch, IVectorArtLibrary? art, ReadOnlySpan<ItemCellState> cells, float time, GraphicsQuality quality)
    {
        BagGrid grid = this.Grid;
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.DrawIcon(batch, art, grid.SlotRect(i), in cells[i], time, quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, ReadOnlySpan<ItemCellState> cells, ReadOnlySpan<ItemSlot> bag)
    {
        BagGrid grid = this.Grid;
        int used = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, grid.SlotRect(i), in cells[i]);
            used += bag[i].IsEmpty ? 0 : 1;
        }

        grid.DrawCaption(spriteBatch, fonts.Ui, used);
    }
}
