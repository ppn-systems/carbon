// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>
/// Where a strike lands near a player, never on a roof nor in a village, and who is warned of it: those who can see the
/// spot (ADR-091 D4). Call under the world lock.
/// </summary>
internal sealed class StrikeWarning(
    WeatherRules? rules,
    Rain rain,
    ChunkWorld2D ground,
    WorldSimulation simulation,
    AreaOfInterest viewers,
    OutboundTickBuffer outbound)
{
    private readonly List<ulong> _viewers = new(64);

    /// <summary>Picks the spot of a strike that lands on <paramref name="strikeTick"/> near the player, and warns of it.</summary>
    public bool TryWarnNearLocked(PlayerState state, ulong strikeTick, ref DeterministicRandom random, out Vector2 position)
    {
        position = default;
        if (state.IsDead || state.IsCreative || state.Bout is not null || !simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 player = simulation.Entities.GetTransform(state.Entity).Position;
        if (!rain.IsUnderOpenSky(player))
        {
            return false;
        }

        float tileSize = ground.TileSize;
        float angle = random.NextFloat() * MathF.Tau;
        float distance = rules!.StrikeDistanceTiles(random.NextFloat()) * tileSize;
        position = player + new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);

        // Never into a village, nor so close that the ring reaches into one.
        if (!rain.IsUnderOpenSky(position) ||
            (ground.Generator.Landmarks?.IsNearAny(
                TileSpace.TileOf(position.X, tileSize),
                TileSpace.TileOf(position.Y, tileSize),
                (int)MathF.Ceiling(LightningWarningEvent.RadiusTiles)) ?? false))
        {
            return false;
        }

        viewers.CollectViewers(position, _viewers);
        for (int i = 0; i < _viewers.Count; i++)
        {
            outbound.Pending.LightningWarnings.Add(new OutboundLightningWarning(_viewers[i], position.X, position.Y, strikeTick));
        }

        return true;
    }
}
