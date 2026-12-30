// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// One straight piece of a coast: a side of a land tile or the 45 degree edge of its cut corner, or (for seams) a side
/// between two grounds. <paramref name="From"/> and <paramref name="To"/> run along the axis (x, or y when
/// <paramref name="Upright"/>); <paramref name="PerpFrom"/> and <paramref name="PerpTo"/> are the other coordinate there.
/// </summary>
/// <param name="From">Start along the axis, in world units.</param>
/// <param name="To">End along the axis, greater than <paramref name="From"/>.</param>
/// <param name="PerpFrom">The other coordinate at <paramref name="From"/>.</param>
/// <param name="PerpTo">The other coordinate at <paramref name="To"/>.</param>
/// <param name="Inland">+1 or -1: the way into the land (for a seam, into the weaker ground) on the other axis.</param>
/// <param name="Upright">Whether the edge runs north to south.</param>
internal readonly record struct GroundEdge(float From, float To, float PerpFrom, float PerpTo, int Inland, bool Upright)
{
    /// <summary>The most art pixels any line lies from its edge (a seam's; a waterline keeps to fewer).</summary>
    public const int DeepestLine = 7;

    /// <summary>How far, in art pixels, a band may reach past the end of its edge, round the corner.</summary>
    public const int Cap = 14;

    /// <summary>The most columns of one edge with its caps: a tile is 21 and a third art pixels.</summary>
    public const int Columns = 23 + (2 * Cap);

    /// <summary>Gets whether the next tile's edge carries the line on past <see cref="From"/>.</summary>
    public bool RunsOnFrom { get; init; }

    /// <summary>Gets whether the next tile's edge carries the line on past <see cref="To"/>.</summary>
    public bool RunsOnTo { get; init; }

    /// <summary>Gets whether the edge is the hypotenuse of a cut corner.</summary>
    public bool IsDiagonal => this.PerpFrom != this.PerpTo;

    /// <summary>Gets the first art pixel column of the edge's buffer, along its axis.</summary>
    public int FirstColumn => ArtPixels.At(this.From) - Cap;

    /// <summary>Gets the direction into the land, unit length.</summary>
    public Vector2 ToLand
    {
        get
        {
            if (!this.IsDiagonal)
            {
                return this.Upright ? new Vector2(this.Inland, 0f) : new Vector2(0f, this.Inland);
            }

            float slope = this.PerpTo > this.PerpFrom ? 1f : -1f;
            return Vector2.Normalize(new Vector2(-slope * this.Inland, this.Inland));
        }
    }

    /// <summary>Gets whether the water lies south or south-east of the land, so the bank is seen from the front.</summary>
    public bool ShowsItsFace => this.ToLand.Y < -0.1f;

    /// <summary>Gets whether the edge looks away from the light of the upper left (water to the south or east).</summary>
    public bool IsShaded
    {
        get
        {
            Vector2 n = this.ToLand;
            return n.X + n.Y < -0.1f;
        }
    }

    /// <summary>
    /// Gets the columns of the line, counted from <see cref="FirstColumn"/>, that anything reads: the edge itself, and
    /// past an end that does not run on, <paramref name="cap"/> more.
    /// </summary>
    public (int Start, int End) LineColumns(int cap)
    {
        // Past an end that runs on, a cut's band still reads a few columns to hold its far end.
        int on = this.IsDiagonal ? 5 : 1;
        int start = Cap - (this.RunsOnFrom ? on : cap);
        int end = ArtPixels.At(this.To) - this.FirstColumn + 1 + (this.RunsOnTo ? on : cap);
        return (Math.Max(0, start), Math.Min(Columns, end));
    }

    /// <summary>
    /// Gets the other coordinate, on the art pixel grid, of the point <paramref name="depth"/> art pixels into the land
    /// from the edge at <paramref name="along"/>. A line lies there: on a cut too, so it steps as it does elsewhere.
    /// </summary>
    public float Across(float along, float depth) => ArtPixels.Snap(this.PerpAt(along)) + (this.Inland * ArtPixels.Size * depth);

    /// <summary>Gets the length in art pixels.</summary>
    public float Pixels => (this.To - this.From) / ArtPixels.Size;

    /// <summary>Gets the piece of the edge from <paramref name="pixels"/> art pixels along it, <paramref name="length"/> long.</summary>
    public GroundEdge Part(float pixels, float length)
    {
        float from = MathF.Min(this.From + (pixels * ArtPixels.Size), this.To);
        float to = MathF.Min(from + (length * ArtPixels.Size), this.To);
        return this with { From = from, To = to, PerpFrom = this.PerpAt(from), PerpTo = this.PerpAt(to) };
    }

    /// <summary>Gets the world position of the point of the edge at <paramref name="along"/>, held to the edge.</summary>
    public Vector2 PointAt(float along)
    {
        float perp = this.PerpAt(along);
        along = Math.Clamp(along, this.From, this.To);
        return this.Upright ? new Vector2(perp, along) : new Vector2(along, perp);
    }

    /// <summary>Gets the other coordinate of the edge at <paramref name="along"/>, held to the edge.</summary>
    public float PerpAt(float along) =>
        this.PerpFrom + ((this.PerpTo - this.PerpFrom) * Math.Clamp((along - this.From) / (this.To - this.From), 0f, 1f));
}
