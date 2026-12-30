// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>A chunk waiting in this frame's plan.</summary>
/// <param name="Urgency">The rank it was given.</param>
/// <param name="Behind">How far behind the walk it lies: less is baked first.</param>
/// <param name="Distance">The squared distance to the middle of the view, in chunks.</param>
/// <param name="Bake">What to bake.</param>
internal readonly record struct ChunkBakeCandidate(ChunkBakeUrgency Urgency, float Behind, float Distance, ChunkBake Bake)
{
    /// <summary>Orders candidates: by urgency, then the way walked, then nearness; the key settles the rest.</summary>
    public static int Compare(ChunkBakeCandidate a, ChunkBakeCandidate b)
    {
        int order = a.Urgency.CompareTo(b.Urgency);
        order = order != 0 ? order : a.Behind.CompareTo(b.Behind);
        order = order != 0 ? order : a.Distance.CompareTo(b.Distance);
        return order != 0 ? order : a.Bake.Key.CompareTo(b.Bake.Key);
    }
}
