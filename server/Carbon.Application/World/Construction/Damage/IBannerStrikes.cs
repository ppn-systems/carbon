// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Construction.Damage;

/// <summary>
/// Who settles a blow on a war banner (ADR-205 D5). The outposts break and raise pieces through construction, so construction
/// cannot name them. Call under the world lock.
/// </summary>
internal interface IBannerStrikes
{
    /// <summary>Strikes the banner on the tile under its own rule.</summary>
    /// <returns>Whether the blow changed it.</returns>
    bool Strike(StructureStrikes strikes, PlayerState state, int tileX, int tileY, float damage);
}
