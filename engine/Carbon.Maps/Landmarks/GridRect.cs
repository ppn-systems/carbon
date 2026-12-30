// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// A rectangle of whole tiles, or of whole cells, with both ends counted. It is walked row by row, west to east, and a
/// walk allocates nothing.
/// </summary>
public readonly record struct GridRect(int X0, int Y0, int X1, int Y1)
{
    /// <summary>Gets the rectangle of one tile.</summary>
    public static GridRect At(int x, int y) => new(x, y, x, y);

    /// <summary>Gets the tiles of the chunks from the first to the last, both counted.</summary>
    public static GridRect OfChunks(int minChunkX, int minChunkY, int maxChunkX, int maxChunkY) => new(
        minChunkX * Chunk2D.Size,
        minChunkY * Chunk2D.Size,
        ((maxChunkX + 1) * Chunk2D.Size) - 1,
        ((maxChunkY + 1) * Chunk2D.Size) - 1);

    /// <summary>Gets the rectangle wider by <paramref name="by"/> on every side.</summary>
    public GridRect Grown(int by) => new(this.X0 - by, this.Y0 - by, this.X1 + by, this.Y1 + by);

    /// <summary>Gets whether the rectangle holds the point.</summary>
    public bool Contains(int x, int y) => x >= this.X0 && x <= this.X1 && y >= this.Y0 && y <= this.Y1;

    /// <summary>Walks every point of the rectangle.</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>The walk of a <see cref="GridRect"/>.</summary>
    public struct Enumerator
    {
        private readonly GridRect _rect;
        private int _x;
        private int _y;

        internal Enumerator(GridRect rect)
        {
            _rect = rect;
            _x = rect.X0 - 1;
            _y = rect.Y0;
        }

        /// <summary>Gets the point the walk stands on.</summary>
        public readonly (int X, int Y) Current => (_x, _y);

        /// <summary>Steps to the next point.</summary>
        public bool MoveNext()
        {
            if (_x < _rect.X1)
            {
                _x++;
            }
            else
            {
                _x = _rect.X0;
                _y++;
            }

            return _x <= _rect.X1 && _y <= _rect.Y1;
        }
    }
}
