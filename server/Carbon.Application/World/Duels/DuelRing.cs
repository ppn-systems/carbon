// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Duels;

/// <summary>The ring of a duel on the ground: where it is drawn and who has left it.</summary>
/// <param name="simulation">The simulation (player positions).</param>
/// <param name="proximity">Where the players stand.</param>
/// <param name="tileSize">Tile size in world units.</param>
internal sealed class DuelRing(WorldSimulation simulation, PairProximity proximity, float tileSize)
{
    /// <summary>Gets the point the ring of the two is drawn around.</summary>
    public Vector2 CenterBetween(PlayerState a, PlayerState b) => (proximity.PositionOf(a) + proximity.PositionOf(b)) * 0.5f;

    /// <summary>Records who is outside the ring of an accepted duel. Allocation-free.</summary>
    /// <param name="duel">The duel.</param>
    /// <param name="now">The current tick.</param>
    /// <param name="changed">Whether a side left or came back.</param>
    /// <returns>The side that stayed out too long and so loses, or -1.</returns>
    public int Track(ActiveDuel duel, ulong now, out bool changed)
    {
        float radius = ActiveDuel.RingTiles * tileSize;
        changed = false;
        for (int side = 0; side < 2; side++)
        {
            PlayerState state = duel.Fighters[side]!.State;
            bool outside = simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(proximity.PositionOf(state), duel.Center) > radius * radius;
            if (duel.TryCross(side, outside, now))
            {
                changed = true;
            }
            else if (duel.HasStayedOut(side, now))
            {
                return side;
            }
        }

        return -1;
    }
}
