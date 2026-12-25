// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Where everything of the character sheet stands: who the hero is and the numbers it has on the left, the attributes it
/// can raise on the right.
/// </summary>
internal readonly record struct CharacterSheetLayout(PlayerModalLayout Window)
{
    private const float LineHeight = 20f;

    private const float LeftWidth = 212f;
    private const float CardPad = 12f;
    private const float ListTop = 72f;
    private const float GroupGap = 4f;
    private const float AttributesTop = 40f;
    private const float AttributePitch = 45f;
    private const float AttributeHeight = 42f;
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

    /// <summary>Gets line <paramref name="line"/> of the hero's identity: name, realm, Power.</summary>
    public RectangleF IdentityLine(int line)
    {
        RectangleF card = this.LeftCard;
        float pad = this.Units(CardPad);
        return new RectangleF(card.X + pad, card.Y + this.Units(10f + (line * 18f)), card.Width - (pad * 2f), this.Units(18f));
    }

    /// <summary>Gets row <paramref name="row"/> of the numbers; <paramref name="groupsAbove"/> groups end above it.</summary>
    public RectangleF StatRow(int row, int groupsAbove)
    {
        RectangleF card = this.LeftCard;
        float pad = this.Units(CardPad);
        float height = this.Units(LineHeight);
        float top = card.Y + this.Units(ListTop) + (row * height) + (groupsAbove * this.Units(GroupGap));
        return new RectangleF(card.X + pad, top, card.Width - (pad * 2f), height);
    }

    public RectangleF AttributesHeader
    {
        get
        {
            RectangleF card = this.RightCard;
            float pad = this.Units(CardPad);
            return new RectangleF(card.X + pad, card.Y + pad, card.Width - (pad * 2f), this.Units(20f));
        }
    }

    public RectangleF AttributeRow(int row)
    {
        RectangleF card = this.RightCard;
        float pad = this.Units(UiMetrics.Space2);
        float top = card.Y + this.Units(AttributesTop) + (row * this.Units(AttributePitch));
        return new RectangleF(card.X + pad, top, card.Width - (pad * 2f), this.Units(AttributeHeight));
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

    private float Units(float units) => MathF.Round(units * this.Window.Scale);
}
