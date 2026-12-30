// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// Cells in rows of <paramref name="Columns"/>: the rooms of a container, the lines of an offer. Where they are, which one
/// is under the pointer, and the three passes that draw them.
/// </summary>
internal readonly record struct CellGrid(Vector2 Origin, ItemCellSize Size, int Count, int Columns = BagGrid.Columns)
{
    public float Width => (this.Columns * this.Side) + ((this.Columns - 1) * ItemCell.Gap);

    public float Height
    {
        get
        {
            int rows = (this.Count + this.Columns - 1) / this.Columns;
            return (rows * this.Side) + (Math.Max(0, rows - 1) * ItemCell.Gap);
        }
    }

    private float Side => ItemCell.Side(this.Size);

    public RectangleF SlotRect(int index)
    {
        float pitch = this.Side + ItemCell.Gap;
        return new RectangleF(this.Origin.X + (index % this.Columns * pitch), this.Origin.Y + (index / this.Columns * pitch), this.Side, this.Side);
    }

    public bool TryHit(Vector2 point, out int index)
    {
        for (index = 0; index < this.Count; index++)
        {
            if (this.SlotRect(index).Contains(point))
            {
                return true;
            }
        }

        index = -1;
        return false;
    }

    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<ItemCellState> cells)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.Draw(spriteBatch, skin, this.SlotRect(i), in cells[i]);
        }
    }

    public void DrawIcons(GeometryBatch batch, IVectorArtLibrary? art, ReadOnlySpan<ItemCellState> cells, float time, GraphicsQuality quality)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.DrawIcon(batch, art, this.SlotRect(i), in cells[i], time, quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, ReadOnlySpan<ItemCellState> cells)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, this.SlotRect(i), in cells[i]);
        }
    }
}
