// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>
/// The places of the pet window: six cells in two columns on the left, the chosen pet on a stage with its name, trait,
/// gauges and buttons on the right. Drawing, hit test, focus and hover read these.
/// </summary>
/// <param name="Origin">The window's top left corner.</param>
internal readonly record struct PetWindowLayout(Vector2 Origin)
{
    public const float Width = 640f;
    public const float Height = 460f;
    public const int Cells = 6;
    public const int Gauges = 3;
    public const float CellSide = 88f;

    private const float CellPitch = CellSide + UiMetrics.Space2;
    private const float ListWidth = (2f * CellSide) + UiMetrics.Space2;
    private const float Gap = 12f;
    private const float DetailWidth = Width - (2f * UiMetrics.WindowInset) - ListWidth - Gap;
    private const float ButtonHeight = 36f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF FreeLine => new(this.Left, this.Top + (3f * CellPitch), ListWidth, 20f);

    public RectangleF Release => new(this.Left, this.Bottom - 30f, 120f, 30f);

    public RectangleF Stage => new(this.Right - DetailWidth, this.Top, DetailWidth, 168f);

    public RectangleF Name => new(this.Stage.X, this.Stage.Bottom + 8f, DetailWidth, 24f);

    public RectangleF Trait => new(this.Stage.X, this.Name.Bottom + 2f, DetailWidth, 18f);

    public RectangleF Primary => new(this.Stage.X, this.Bottom - ButtonHeight, 196f, ButtonHeight);

    public RectangleF FeedCell => new(this.Primary.Right + Gap, this.Primary.Y, ButtonHeight, ButtonHeight);

    public RectangleF Feed => new(this.FeedCell.Right + 6f, this.Primary.Y, this.Right - this.FeedCell.Right - 6f, ButtonHeight);

    public RectangleF Reason => new(this.FeedCell.X, this.Primary.Y - 20f, this.Right - this.FeedCell.X, 16f);

    /// <summary>Gets what the window says in the middle of its body when there is no pet.</summary>
    public RectangleF Body => new(this.Stage.X, this.Name.Y, DetailWidth, this.Bottom - this.Name.Y);

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    private float Right => this.Origin.X + Width - UiMetrics.WindowInset;

    private float Top => this.Origin.Y + UiMetrics.WindowContentTop;

    private float Bottom => this.Origin.Y + Height - UiMetrics.WindowInset;

    public static PetWindowLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Gets the cell of the stable's place <paramref name="index"/>.</summary>
    public RectangleF Cell(int index) => new(
        this.Left + (index % 2 * CellPitch), this.Top + (index / 2 * CellPitch), CellSide, CellSide);

    /// <summary>Gets a gauge's line of words with its bar under them.</summary>
    public RectangleF Gauge(int index) => new(this.Stage.X, this.Trait.Bottom + 8f + (index * 32f), DetailWidth, 28f);
}
