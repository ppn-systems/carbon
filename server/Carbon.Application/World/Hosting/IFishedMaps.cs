// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Gives a landed catch its chance to bring up a treasure map. Call under the world lock.</summary>
internal interface IFishedMaps
{
    void TryFishUpMap(PlayerState state, Vector2 position);
}
