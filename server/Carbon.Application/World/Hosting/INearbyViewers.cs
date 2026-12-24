// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;

namespace Carbon.Application.World.Hosting;

/// <summary>Finds the connections that see a place. Call under the world lock.</summary>
internal interface INearbyViewers
{
    /// <summary>Clears <paramref name="output"/> and fills it with the connections near <paramref name="target"/>.</summary>
    void CollectViewers(Vector2 target, List<ulong> output);
}
