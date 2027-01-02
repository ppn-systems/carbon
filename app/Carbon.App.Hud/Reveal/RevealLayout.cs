// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// Where everything of a reveal's window stands on a canvas, for a number of things: a header, a stage, a row of cells and
/// the buttons at the foot.
/// </summary>
/// <param name="ViewportWidth">The canvas's width.</param>
/// <param name="ViewportHeight">The canvas's height.</param>
/// <param name="Count">How many things are shown.</param>
internal readonly record struct RevealLayout(float ViewportWidth, float ViewportHeight, int Count)
{
    private const float Width = 680f;
    private const float Height = 486f;
    private const float Header = 38f;
    private const float Inset = 16f;
    private const float StageHeight = 292f;
    private const float CellGap = 10f;
    private const float ButtonWidth = 200f;
    private const float ButtonHeight = 40f;
    private const float ButtonGap = 12f;

    /// <summary>Gets the window.</summary>
    public RectangleF Window => new(
        MathF.Floor((this.ViewportWidth - Width) * 0.5f), MathF.Floor((this.ViewportHeight - Height) * 0.5f), Width, Height);

    /// <summary>Gets the stage, where the picture bursts and the thing that has just stopped stands.</summary>
    public RectangleF Stage
    {
        get
        {
            RectangleF window = this.Window;
            return new RectangleF(window.X + Inset, window.Y + Header + 12f, window.Width - (Inset * 2f), StageHeight);
        }
    }

    /// <summary>Gets the middle of the picture that shakes and bursts.</summary>
    public Vector2 SourceCenter => new(MathF.Floor(this.Window.X + (Width * 0.5f)), this.Stage.Y + 146f);

    /// <summary>Gets the middle of the thing on the stage.</summary>
    public Vector2 ThingCenter => new(this.SourceCenter.X, this.Stage.Y + 120f);

    /// <summary>The cell of the thing at <paramref name="index"/>.</summary>
    public RectangleF Cell(int index)
    {
        float wide = (this.Count * ItemCell.Large) + ((this.Count - 1) * CellGap);
        float x = MathF.Floor(this.SourceCenter.X - (wide * 0.5f)) + (index * (ItemCell.Large + CellGap));
        return new RectangleF(x, this.Stage.Bottom + 14f, ItemCell.Large, ItemCell.Large);
    }

    /// <summary>Gets the button that shows all or closes; it stands to the left when there is a next one to ask for.</summary>
    /// <param name="again">Whether the button for the next draw is there.</param>
    public RectangleF Main(bool again)
    {
        float left = again ? this.SourceCenter.X - (ButtonGap * 0.5f) - ButtonWidth : this.SourceCenter.X - (ButtonWidth * 0.5f);
        return new RectangleF(MathF.Floor(left), this.Window.Bottom - Inset - ButtonHeight, ButtonWidth, ButtonHeight);
    }

    /// <summary>Gets the button that asks for the next draw.</summary>
    public RectangleF Again => new(
        MathF.Floor(this.SourceCenter.X + (ButtonGap * 0.5f)), this.Window.Bottom - Inset - ButtonHeight, ButtonWidth, ButtonHeight);
}
