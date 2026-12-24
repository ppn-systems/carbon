// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Hosting;

/// <summary>Fills in the settlements and cave portals around a position. Call under the world lock.</summary>
internal interface IWorldPopulation
{
    void PopulateAround(Vector2 worldPos);
}
