// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Maps.Props;

namespace Carbon.Application.World.Props;

/// <summary>What a blow on a motherlode brings instead of a prop's yield (ADR-194 D8).</summary>
internal interface IMotherlodeBlows
{
    /// <summary>A blow took durability off the lode on a tile.</summary>
    void Struck(PlayerState state, int tileX, int tileY, in MapProp before, in MapProp after);

    /// <summary>The lode on a tile was cleared by Creative Mode.</summary>
    void Cleared(int tileX, int tileY);
}
