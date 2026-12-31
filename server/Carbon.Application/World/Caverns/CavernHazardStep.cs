// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>Springs the hazard of a dungeon on the player who walks onto it. Call under the world lock.</summary>
internal sealed class CavernHazardStep(
    WorldTraits traits,
    IWorldClock clock,
    float tileSize,
    ChunkWorld2D chunkWorld,
    WorldSimulation simulation,
    CavernHazardStrike strike,
    MineStrength strength) : ICavernHazards
{
    /// <summary>Checks one player; only a dungeon has hazards.</summary>
    public void StepLocked(PlayerState state)
    {
        if (traits.Kind != WorldKind.Dungeon ||
            (long)clock.CurrentTick < state.NextTrapTriggerTick ||
            state.IsUnharmable(clock.CurrentTick) ||
            !simulation.Entities.HasTransform(state.Entity) ||
            !simulation.Entities.HasHealth(state.Entity))
        {
            return;
        }

        Vector2 pos = simulation.Entities.GetTransform(state.Entity).Position;
        (int tileX, int tileY) = TileSpace.TileOf(pos, tileSize);
        if (tileX == state.LastSafeHazardTileX && tileY == state.LastSafeHazardTileY)
        {
            return;
        }

        long nextTrapTick = state.NextTrapTriggerTick;
        CavernHazardEffect effect = CavernHazardService.TryTriggerEffectAtPlayerPosition(
            chunkWorld,
            MineCatalog.Shipped,
            pos,
            simulation.Entities.GetHealth(state.Entity).Max,
            strength.At(tileX, tileY).Tier,
            (long)clock.CurrentTick,
            ref nextTrapTick);
        state.NextTrapTriggerTick = nextTrapTick;

        if (!effect.IsTriggered)
        {
            state.LastSafeHazardTileX = tileX;
            state.LastSafeHazardTileY = tileY;
            return;
        }

        state.LastSafeHazardTileX = int.MinValue;
        state.LastSafeHazardTileY = int.MinValue;
        strike.StrikeLocked(state, in effect, pos);
    }
}
