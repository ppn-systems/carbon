// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>What a trade and a duel ask of the two alike: where they stand and whether they are fighting.</summary>
/// <param name="simulation">The simulation (player positions).</param>
/// <param name="tileSize">Tile size in world units.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class PairProximity(WorldSimulation simulation, float tileSize, ushort tickRate)
{
    /// <summary>Farthest two players may stand apart, in tiles, to agree on a trade or a duel and to carry a trade on.</summary>
    public const float ReachTiles = 4f;

    /// <summary>A player who dealt or took a hit within this many seconds is in combat.</summary>
    public const float CombatWindowSeconds = 5f;

    /// <summary>Gets whether both stand somewhere in the world.</summary>
    public bool ArePlaced(PlayerState a, PlayerState b) =>
        simulation.Entities.HasTransform(a.Entity) && simulation.Entities.HasTransform(b.Entity);

    /// <summary>Gets whether one of the two is in combat.</summary>
    public bool IsInCombat(PlayerState a, PlayerState b, ulong now) =>
        a.IsInCombat(now, tickRate, CombatWindowSeconds) || b.IsInCombat(now, tickRate, CombatWindowSeconds);

    /// <summary>Gets whether the two, who must both be placed, are farther apart than <see cref="ReachTiles"/>.</summary>
    public bool IsOutOfReach(PlayerState a, PlayerState b)
    {
        float reach = ReachTiles * tileSize;
        return Vector2.DistanceSquared(this.PositionOf(a), this.PositionOf(b)) > reach * reach;
    }

    /// <summary>Gets where a placed player stands.</summary>
    public Vector2 PositionOf(PlayerState state) => simulation.Entities.GetTransform(state.Entity).Position;
}
