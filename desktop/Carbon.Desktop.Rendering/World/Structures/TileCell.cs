// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>The tile a structure baker draws: which it is, where its square lies and the sides it goes on from.</summary>
/// <param name="TileX">Tile column.</param>
/// <param name="TileY">Tile row.</param>
/// <param name="X">Left of the square, where it is drawn.</param>
/// <param name="Y">Top of the square, where it is drawn.</param>
/// <param name="Size">Side of the square.</param>
/// <param name="Sides">The sides on which it goes on; what counts is the baker's to say.</param>
internal readonly record struct TileCell(int TileX, int TileY, float X, float Y, float Size, Neighbours Sides)
{
    /// <summary>One of the 32 units a tile is drawn in.</summary>
    public float Unit => this.Size / 32f;

    public bool HasNorth => (this.Sides & Neighbours.North) != 0;

    public bool HasEast => (this.Sides & Neighbours.East) != 0;

    public bool HasSouth => (this.Sides & Neighbours.South) != 0;

    public bool HasWest => (this.Sides & Neighbours.West) != 0;
}
