// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// The frames a builder still has to work on, first in line first. A frame stands in it once, and it holds at most
/// <see cref="Capacity"/> of them. Allocates nothing after it is made.
/// </summary>
public sealed class BuilderBacklog
{
    /// <summary>The most frames that wait.</summary>
    public const int Capacity = 32;

    private readonly (int X, int Y)[] _frames = new (int X, int Y)[Capacity];

    /// <summary>Gets the number of waiting frames.</summary>
    public int Count { get; private set; }

    /// <summary>Gets whether no further frame can wait.</summary>
    public bool IsFull => this.Count == Capacity;

    /// <summary>Gets whether the frame waits.</summary>
    /// <param name="x">Anchor tile X.</param>
    /// <param name="y">Anchor tile Y.</param>
    /// <returns><c>true</c> when it does.</returns>
    public bool Contains(int x, int y) => this.IndexOf(x, y) >= 0;

    /// <summary>
    /// Puts a frame at a place in the line (0 = next; past the end = last). A frame that already waits moves there.
    /// </summary>
    /// <param name="position">Place in the line.</param>
    /// <param name="x">Anchor tile X.</param>
    /// <param name="y">Anchor tile Y.</param>
    /// <returns><c>false</c> when the line is full.</returns>
    public bool TryInsert(int position, int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        _ = this.Remove(x, y);
        if (this.IsFull)
        {
            return false;
        }

        int at = Math.Min(position, this.Count);
        Array.Copy(_frames, at, _frames, at + 1, this.Count - at);
        _frames[at] = (x, y);
        this.Count++;
        return true;
    }

    /// <summary>Takes a frame out of the line.</summary>
    /// <param name="x">Anchor tile X.</param>
    /// <param name="y">Anchor tile Y.</param>
    /// <returns><c>true</c> when it waited.</returns>
    public bool Remove(int x, int y)
    {
        int at = this.IndexOf(x, y);
        if (at < 0)
        {
            return false;
        }

        this.Count--;
        Array.Copy(_frames, at + 1, _frames, at, this.Count - at);
        return true;
    }

    /// <summary>Takes the frame that is next.</summary>
    /// <param name="x">Anchor tile X.</param>
    /// <param name="y">Anchor tile Y.</param>
    /// <returns><c>false</c> when nothing waits.</returns>
    public bool TryTake(out int x, out int y)
    {
        if (this.Count == 0)
        {
            x = 0;
            y = 0;
            return false;
        }

        (x, y) = _frames[0];
        _ = this.Remove(x, y);
        return true;
    }

    /// <summary>Forgets every waiting frame.</summary>
    public void Clear() => this.Count = 0;

    private int IndexOf(int x, int y) => Array.IndexOf(_frames, (x, y), 0, this.Count);
}
