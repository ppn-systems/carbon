// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Smelting;

/// <summary>
/// Where everything of the furnace window is, shared by drawing, clicking and focus: one card with the ore over the fuel on
/// the left, the ingots on the right and the fire between them, and the bag below.
/// </summary>
public readonly record struct FurnaceLayout
{
    /// <summary>The width of the window.</summary>
    public const float Width = 484f;

    /// <summary>The height of the window.</summary>
    public const float Height = 480f;

    private const float CardHeight = 168f;
    private const float CaptionHeight = 16f;
    private const float FlameSide = 40f;

    private readonly Vector2 _origin;

    private FurnaceLayout(Vector2 origin) => _origin = origin;

    /// <summary>Gets the window.</summary>
    public RectangleF Window => new(_origin.X, _origin.Y, Width, Height);

    /// <summary>Gets the close cross.</summary>
    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    /// <summary>Gets the card of the furnace itself.</summary>
    public RectangleF Card => new(
        _origin.X + UiMetrics.WindowInset, _origin.Y + UiMetrics.WindowContentTop, Width - (2f * UiMetrics.WindowInset), CardHeight);

    /// <summary>Gets the ore cell.</summary>
    public RectangleF Input => new(this.Card.X + UiMetrics.CardInset, this.Card.Y + UiMetrics.CardInset + CaptionHeight - 4f, ItemCell.Large, ItemCell.Large);

    /// <summary>Gets the fuel cell.</summary>
    public RectangleF Fuel => new(this.Input.X, this.Card.Bottom - UiMetrics.CardInset - ItemCell.Large, ItemCell.Large, ItemCell.Large);

    /// <summary>Gets the ingot cell.</summary>
    public RectangleF Output => new(
        this.Card.Right - UiMetrics.CardInset - ItemCell.Large, this.Card.Y + ((CardHeight - ItemCell.Large) * 0.5f), ItemCell.Large, ItemCell.Large);

    /// <summary>Gets where the flame burns.</summary>
    public RectangleF Flame => new(MathF.Round(this.Between.X + ((this.Between.Width - FlameSide) * 0.5f)), this.Card.Y + 30f, FlameSide, FlameSide);

    /// <summary>Gets the gauge of the current smelt.</summary>
    public RectangleF Gauge => new(this.Between.X + UiMetrics.Space4, this.Card.Y + 84f, this.Between.Width - (2f * UiMetrics.Space4), 8f);

    /// <summary>Gets the line under the gauge: the seconds left, or why nothing burns.</summary>
    public RectangleF Status => new(this.Between.X, this.Card.Y + 102f, this.Between.Width, 20f);

    internal BagPane Bag => new(new Vector2(this.Card.X, this.Card.Bottom + UiMetrics.WindowCardGap), ItemCellSize.Medium);

    // The column between the two cells on the left and the ingots.
    private RectangleF Between
    {
        get
        {
            float left = this.Input.Right + UiMetrics.Space4;
            return new RectangleF(left, this.Card.Y, this.Output.X - UiMetrics.Space4 - left, CardHeight);
        }
    }

    /// <summary>Lays the window out centred on the viewport.</summary>
    public static FurnaceLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Gets the caption line over one of the three cells.</summary>
    public static RectangleF CaptionOver(in RectangleF cell) => new(cell.X - 8f, cell.Y - CaptionHeight, cell.Width + 16f, CaptionHeight);

    /// <summary>Gets where bag slot <paramref name="slot"/> is.</summary>
    public RectangleF BagRect(int slot) => this.Bag.SlotRect(slot);

    /// <summary>Gets what is under <paramref name="point"/>; <paramref name="bagSlot"/> says which bag cell.</summary>
    public FurnaceTarget HitTest(Vector2 point, out int bagSlot)
    {
        bagSlot = -1;
        if (this.Close.Contains(point))
        {
            return FurnaceTarget.Close;
        }

        if (this.Input.Contains(point))
        {
            return FurnaceTarget.Input;
        }

        if (this.Fuel.Contains(point))
        {
            return FurnaceTarget.Fuel;
        }

        if (this.Output.Contains(point))
        {
            return FurnaceTarget.Output;
        }

        return this.Bag.TryHit(point, out bagSlot) ? FurnaceTarget.Bag : FurnaceTarget.None;
    }
}
