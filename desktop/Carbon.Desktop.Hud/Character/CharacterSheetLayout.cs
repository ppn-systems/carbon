// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Where everything of the character sheet stands: the hero and every value they have on the left, the attributes they can
/// raise on the right.
/// </summary>
internal readonly record struct CharacterSheetLayout(PlayerModalLayout Window)
{
    private const float LeftWidth = 212f;
    private const float CardPad = 12f;

    private const float WellSide = 52f;
    private const float WellTop = 36f;

    private const float ValuesTop = 108f;
    private const float CaptionHeight = 19f;
    private const float ValueHeight = 20f;
    private const float GroupGap = 3f;

    private const float RowsTop = 54f;
    private const float RowPitch = 43f;
    private const float RowHeight = 41f;
    private const float PlusSide = 28f;

    public static CharacterSheetLayout For(int viewportWidth, int viewportHeight) =>
        new(PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight));

    public RectangleF LeftCard => new(this.Window.ContentX, this.Window.ContentY, this.Units(LeftWidth), this.Window.ContentH);

    public RectangleF RightCard
    {
        get
        {
            float left = this.LeftCard.Right + this.Units(UiMetrics.Space2);
            return new RectangleF(left, this.Window.ContentY, this.Window.ContentX + this.Window.ContentW - left, this.Window.ContentH);
        }
    }

    /// <summary>Gets the line of the hero's name, across the left card.</summary>
    public RectangleF Name => this.InLeft(8f, 22f);

    /// <summary>Gets the well the hero's bust stands in.</summary>
    public RectangleF Well
    {
        get
        {
            RectangleF card = this.LeftCard;
            float side = this.Units(WellSide);
            return new RectangleF(card.X + this.Units(CardPad), card.Y + this.Units(WellTop), side, side);
        }
    }

    /// <summary>Gets line <paramref name="line"/> beside the well: title or realm, level, Power.</summary>
    public RectangleF Beside(int line)
    {
        RectangleF well = this.Well;
        RectangleF card = this.LeftCard;
        float left = well.Right + this.Units(UiMetrics.Space2);
        float top = well.Y + this.Units((line * 15f) - 1f);
        return new RectangleF(left, top, card.Right - this.Units(CardPad) - left, this.Units(15f));
    }

    /// <summary>Gets the gauge of the way to the next realm, level with the foot of the well.</summary>
    public RectangleF Gauge
    {
        get
        {
            RectangleF beside = this.Beside(0);
            float height = this.Units(5f);
            return new RectangleF(beside.X, this.Well.Bottom - height, beside.Width, height);
        }
    }

    /// <summary>Gets the line under the well that says how much is missing to the next realm.</summary>
    public RectangleF Way => this.InLeft(92f, 14f);

    /// <summary>Gets the caption of <paramref name="group"/>.</summary>
    public RectangleF GroupCaption(SheetGroup group)
    {
        int groups = (int)group;
        int above = FirstOf(group);
        float top = ValuesTop + (groups * (CaptionHeight + GroupGap)) + (above * ValueHeight);
        return this.InLeft(top, CaptionHeight);
    }

    /// <summary>Gets the line of value <paramref name="index"/> of <see cref="SheetValues.All"/>.</summary>
    public RectangleF ValueRow(int index)
    {
        SheetGroup group = SheetValues.All[index].Group;
        int groups = (int)group;
        float top = ValuesTop + ((groups + 1) * CaptionHeight) + (groups * GroupGap) + (index * ValueHeight);
        return this.InLeft(top, ValueHeight);
    }

    public RectangleF AttributesHeader
    {
        get
        {
            RectangleF card = this.RightCard;
            float pad = this.Units(CardPad);
            return new RectangleF(card.X + pad, card.Y + this.Units(10f), card.Width - (pad * 2f), this.Units(22f));
        }
    }

    /// <summary>Gets the line under the header that says where Potential comes from.</summary>
    public RectangleF Hint
    {
        get
        {
            RectangleF header = this.AttributesHeader;
            return new RectangleF(header.X, header.Bottom + this.Units(2f), header.Width, this.Units(15f));
        }
    }

    public RectangleF AttributeRow(int row)
    {
        RectangleF card = this.RightCard;
        float pad = this.Units(UiMetrics.Space2);
        float top = card.Y + this.Units(RowsTop) + (row * this.Units(RowPitch));
        return new RectangleF(card.X + pad, top, card.Width - (pad * 2f), this.Units(RowHeight));
    }

    public RectangleF Plus(int row)
    {
        RectangleF box = this.AttributeRow(row);
        float side = this.Units(PlusSide);
        return new RectangleF(box.Right - side - this.Units(6f), box.Y + MathF.Floor((box.Height - side) * 0.5f), side, side);
    }

    public RectangleF RespecButton
    {
        get
        {
            RectangleF back = PlayerModalTabs.GetBackToInventoryButtonRect(this.Window);
            float width = this.Units(116f);
            return new RectangleF(back.X - this.Units(UiMetrics.Space2) - width, back.Y, width, back.Height);
        }
    }

    private static int FirstOf(SheetGroup group)
    {
        int index = 0;
        while (index < SheetValues.All.Length && SheetValues.All[index].Group < group)
        {
            index++;
        }

        return index;
    }

    private RectangleF InLeft(float top, float height)
    {
        RectangleF card = this.LeftCard;
        float pad = this.Units(CardPad);
        return new RectangleF(card.X + pad, card.Y + this.Units(top), card.Width - (pad * 2f), this.Units(height));
    }

    private float Units(float units) => MathF.Round(units * this.Window.Scale);
}
