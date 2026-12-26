// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// The tiles a piece, a site or a ruin takes: a rectangle anchored on its top-left tile. Walked row by row without
/// allocating.
/// </summary>
/// <param name="AnchorX">World tile X of the top-left tile.</param>
/// <param name="AnchorY">World tile Y of the top-left tile.</param>
/// <param name="Width">Tiles from left to right.</param>
/// <param name="Height">Tiles from top to bottom.</param>
public readonly record struct Footprint(int AnchorX, int AnchorY, int Width, int Height)
{
    /// <summary>Gets the footprint of one tile.</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <returns>The footprint.</returns>
    public static Footprint Tile(int tileX, int tileY) => new(tileX, tileY, 1, 1);

    /// <summary>Gets whether the tile is one of these.</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <returns><see langword="true"/> when covered.</returns>
    public bool Covers(int tileX, int tileY) =>
        tileX >= this.AnchorX && tileX - this.AnchorX < this.Width &&
        tileY >= this.AnchorY && tileY - this.AnchorY < this.Height;

    /// <summary>
    /// Gets how many tiles an actor on a tile is away from the nearest of these, counting a diagonal step as one.
    /// </summary>
    /// <param name="tileX">The actor's world tile X.</param>
    /// <param name="tileY">The actor's world tile Y.</param>
    /// <returns>The distance in tiles; 0 on one of them.</returns>
    public int DistanceTo(int tileX, int tileY)
    {
        int dx = Math.Max(Math.Max(this.AnchorX - tileX, tileX - (this.AnchorX + this.Width - 1)), 0);
        int dy = Math.Max(Math.Max(this.AnchorY - tileY, tileY - (this.AnchorY + this.Height - 1)), 0);
        return Math.Max(dx, dy);
    }

    /// <summary>Walks the tiles row by row, the anchor first.</summary>
    /// <returns>The walk.</returns>
    public Walk GetEnumerator() => new(this);

    /// <summary>A walk over the tiles of a footprint.</summary>
    public struct Walk
    {
        private readonly Footprint _footprint;
        private int _next;

        internal Walk(Footprint footprint)
        {
            _footprint = footprint;
            _next = 0;
            this.Current = default;
        }

        /// <summary>Gets the tile the walk stands on.</summary>
        public (int X, int Y) Current { get; private set; }

        /// <summary>Steps to the next tile.</summary>
        /// <returns><see langword="false"/> past the last.</returns>
        public bool MoveNext()
        {
            if (_footprint.Width <= 0 || _next >= _footprint.Width * _footprint.Height)
            {
                return false;
            }

            this.Current = (_footprint.AnchorX + (_next % _footprint.Width), _footprint.AnchorY + (_next / _footprint.Width));
            _next++;
            return true;
        }
    }
}
