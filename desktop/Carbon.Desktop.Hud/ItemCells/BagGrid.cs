// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// The bag as every window shows it: a caption with its fill, nine columns, three rows, a hairline and the hotbar row last.
/// </summary>
internal readonly record struct BagGrid(Vector2 Origin, ItemCellSize Size)
{
    public const int Columns = 9;
    public const float CaptionHeight = 24f;
    public const float HotbarGap = 10f;

    private const int BagRows = 3;

    public float Side => ItemCell.Side(this.Size);

    public float Width => (Columns * this.Side) + ((Columns - 1) * ItemCell.Gap);

    public float Height => CaptionHeight + ((BagRows + 1) * this.Side) + ((BagRows - 1) * ItemCell.Gap) + HotbarGap;

    /// <summary>Gets where slot <paramref name="slot"/> is: 0 to 8 are the hotbar row, the bag follows from 9.</summary>
    public RectangleF SlotRect(int slot)
    {
        float pitch = this.Side + ItemCell.Gap;
        float top = this.Origin.Y + CaptionHeight;
        int column = slot % Columns;
        float y = slot < Columns
            ? top + (BagRows * this.Side) + ((BagRows - 1) * ItemCell.Gap) + HotbarGap
            : top + (((slot / Columns) - 1) * pitch);
        return new RectangleF(this.Origin.X + (column * pitch), y, this.Side, this.Side);
    }

    /// <summary>Finds the slot under <paramref name="point"/> among the first <paramref name="count"/>.</summary>
    public bool TryHit(Vector2 point, out int slot, int count = PlayerInventoryLayout.BagLimit)
    {
        for (slot = 0; slot < count; slot++)
        {
            if (this.SlotRect(slot).Contains(point))
            {
                return true;
            }
        }

        slot = -1;
        return false;
    }

    /// <summary>Draws the hairline above the hotbar row in a skin pass.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float y = this.SlotRect(0).Y - MathF.Round(HotbarGap * 0.5f);
        skin.DrawEdge(spriteBatch, new RectangleF(this.Origin.X, y, this.Width, 1f), UiSide.Top, 1f, UiPalette.Hairline);
    }

    /// <summary>Draws "Bag" and how full it is, in a text pass.</summary>
    public void DrawCaption(SpriteBatch spriteBatch, BitmapFont font, int used)
    {
        Span<char> fill = stackalloc char[16];
        CaptionLine.Draw(
            spriteBatch, font, new RectangleF(this.Origin.X, this.Origin.Y, this.Width, CaptionHeight), GameText.Get("inventory.bag"),
            CaptionLine.Fill(fill, used, PlayerInventoryLayout.BagLimit));
    }
}
