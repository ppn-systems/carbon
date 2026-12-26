// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.AI.Components;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>Rain puts out burning on anyone under the open sky, players and monsters alike (ADR-091 D3). Call under the world lock.</summary>
internal sealed class RainOnFire(Rain rain, PlayerRegistry players, WorldSimulation simulation, StatusEffectService statusEffects)
{
    public void ExtinguishLocked()
    {
        if (!rain.IsRaining)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            this.ExtinguishUnderOpenSkyLocked(pair.Value.Entity);
        }

        ReadOnlySpan<int> monsters = simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        for (int i = 0; i < monsters.Length; i++)
        {
            this.ExtinguishUnderOpenSkyLocked(simulation.Entities.GetEntity(monsters[i]));
        }
    }

    private void ExtinguishUnderOpenSkyLocked(Entity entity)
    {
        if (statusEffects.TryGetBuffer(entity, out Carbon.Combat.Statuses.StatusEffectBuffer buffer) &&
            buffer.HasExtinguishedByWater &&
            simulation.Entities.HasTransform(entity) &&
            rain.IsUnderOpenSky(simulation.Entities.GetTransform(entity).Position))
        {
            _ = statusEffects.ExtinguishInWater(entity, Carbon.Maps.Hydrology.WaterDepthTier.Shallow);
        }
    }
}
