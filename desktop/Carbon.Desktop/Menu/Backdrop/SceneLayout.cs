// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using System;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// Where everything of the title scene stands on a grid: the lines of the landscape, the camp on the left and right, and
/// the calm middle that stays dim behind the title and the buttons.
/// </summary>
internal sealed class SceneLayout(CellGrid grid)
{
    public CellGrid Grid { get; } = grid;

    public int Columns => this.Grid.Columns;

    public int Rows => this.Grid.Rows;

    /// <summary>Gets the leftmost cell a still layer paints.</summary>
    public int Left => -CellGrid.Margin;

    /// <summary>Gets the cell after the rightmost one a still layer paints.</summary>
    public int Right => this.Columns + CellGrid.Margin;

    /// <summary>Gets the far shore of the lake.</summary>
    public int Horizon => this.Y(0.625f);

    /// <summary>Gets the row the lake ends in the middle.</summary>
    public int Shore => this.Y(0.775f);

    /// <summary>Gets the row the camp and the cottage stand on.</summary>
    public int Ground => this.Y(0.875f);

    public int CalmLeft => (int)MathF.Ceiling(this.Columns * 0.27f);

    public int CalmRight => (int)(this.Columns * 0.73f);

    public int CalmTop => this.Y(0.16f);

    public int CalmBottom => this.Y(0.70f);

    public int MoonX => this.X(0.775f);

    public int MoonY => this.Y(0.17f);

    public int MoonRadius => 13;

    public int TentX => this.X(0.098f);

    public int FireX => this.TentX + 49;

    public int HeroX => this.FireX + 24;

    public int LogX => this.HeroX + 6;

    public int CottageLeft => this.Columns - 76;

    public int LanternX => this.CottageLeft - 13;

    /// <summary>Gets the column the lantern hangs at, from the arm of its post.</summary>
    public int LanternLightX => this.LanternX - 8;

    /// <summary>Gets the row the lantern hangs at.</summary>
    public int LanternLightY => this.Ground - 22;

    public int WaystoneX => this.CottageLeft - 27;

    /// <summary>Gets the column of the cottage's chimney.</summary>
    public int ChimneyX => this.CottageLeft + 45;

    /// <summary>Gets the row smoke leaves the chimney.</summary>
    public int ChimneyY => this.Ground - 58;

    public int X(float share) => (int)MathF.Round(this.Columns * share);

    public int Y(float share) => (int)MathF.Round(this.Rows * share);

    /// <summary>Returns whether a cell lies in the calm middle.</summary>
    public bool IsCalm(int x, int y) => x >= this.CalmLeft && x < this.CalmRight && y >= this.CalmTop && y < this.CalmBottom;

    /// <summary>Returns how far a column is from the calm middle, in cells; 0 inside it.</summary>
    public int Aside(int x) => Math.Max(0, Math.Max(this.CalmLeft - x, x - this.CalmRight + 1));

    /// <summary>Returns the row where the near ground begins in a column: high at both sides, low in the middle.</summary>
    public int GroundEdge(int x)
    {
        float t = Math.Clamp(MathF.Abs((x / (float)this.Columns) - 0.5f) * 2f, 0f, 1f);
        float side = Math.Clamp((t - 0.28f) / 0.42f, 0f, 1f);
        side = side * side * (3f - (2f * side));
        float bumps = (MathF.Sin(x * 0.091f) * 1.6f) + (MathF.Sin((x * 0.23f) + 2f) * 0.8f);
        return this.Shore + (int)MathF.Round(5f - (side * ((this.Rows * 0.047f) + 5f)) + bumps);
    }
}
