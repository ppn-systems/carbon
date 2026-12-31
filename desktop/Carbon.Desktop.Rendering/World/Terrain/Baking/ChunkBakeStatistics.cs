// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics;

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>What the bakes cost. The first bake (JIT warm-up) is left out of the time.</summary>
internal sealed class ChunkBakeStatistics
{
    private long _ticks;

    /// <summary>Gets the chunks baked.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the chunks that were in view before they had a mesh.</summary>
    public int Unplanned { get; private set; }

    /// <summary>Gets the vertices of all the meshes baked.</summary>
    public long Vertices { get; private set; }

    /// <summary>Gets the average time of a bake after the first, in milliseconds (0 until two chunks have been baked).</summary>
    public double AverageMilliseconds => this.Count < 2 ? 0d : Stopwatch.GetElapsedTime(0, _ticks).TotalMilliseconds / (this.Count - 1);

    /// <summary>Counts one bake.</summary>
    /// <param name="reason">Why it was baked.</param>
    /// <param name="ticks">Its duration in <see cref="Stopwatch"/> ticks.</param>
    /// <param name="vertices">The vertices of its mesh.</param>
    public void Record(ChunkBakeReason reason, long ticks, int vertices)
    {
        this.Unplanned += reason == ChunkBakeReason.Missing ? 1 : 0;
        this.Vertices += vertices;
        if (++this.Count > 1)
        {
            _ticks += ticks;
        }
    }
}
