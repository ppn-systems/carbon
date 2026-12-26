// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>A prop a structure stands on is gone.</summary>
internal static class PropsBeneath
{
    /// <summary>Destroys the prop on a tile of a chunk, if one that can be destroyed stands there.</summary>
    public static void Take(Chunk2D chunk, int localX, int localY)
    {
        int index = chunk.Props.FindIndexAt(localX, localY);
        if (index >= 0 && chunk.Props[index].Destructibility.IsDestructible && !chunk.Props[index].Destructibility.IsDestroyed)
        {
            chunk.Props.Set(index, chunk.Props[index] with { Destructibility = chunk.Props[index].Destructibility.ApplyDamage(float.MaxValue) });
        }
    }
}
