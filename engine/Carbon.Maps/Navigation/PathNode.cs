// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Navigation;

/// <summary>A tile a search has seen: the cheapest way to it so far and the guess of the way left.</summary>
internal struct PathNode
{
    public int X;
    public int Y;

    /// <summary>The node the cheapest way comes from, or -1.</summary>
    public int ParentIndex;

    /// <summary>Cost from the start.</summary>
    public float G;

    /// <summary>Guessed cost to the goal.</summary>
    public float H;

    /// <summary>Whether the node was expanded.</summary>
    public bool Closed;

    public readonly float F => this.G + this.H;
}
