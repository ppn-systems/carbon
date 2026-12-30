// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>
/// Who stands in the ring of a strike and under the open sky, and what a share of their maximum health does to each
/// (ADR-091 D4). Structures are not touched. Call under the world lock.
/// </summary>
internal sealed class LightningStrike(
    WeatherRules? rules,
    Rain rain,
    WorldSimulation simulation,
    PlayerRegistry players,
    ChunkWorld2D ground,
    LightningPlayerBlow playerBlow,
    LightningMonsterBlow monsterBlow)
{
    private const int TargetCap = 64;

    private readonly Entity[] _targets = new Entity[TargetCap];

    public void LandLocked(Vector2 position)
    {
        if (rules is null)
        {
            return;
        }

        float radius = LightningWarningEvent.RadiusTiles * ground.TileSize;
        simulation.Overlaps.Circle(position, radius, _targets, out int count, WorldLayers.Player | WorldLayers.Monster);
        for (int i = 0; i < count; i++)
        {
            Entity target = _targets[i];
            if (!simulation.Entities.IsAlive(target) || !simulation.Entities.HasTransform(target) ||
                !simulation.Entities.HasHealth(target))
            {
                continue;
            }

            Vector2 at = simulation.Entities.GetTransform(target).Position;
            if (Vector2.DistanceSquared(at, position) > radius * radius || !rain.IsUnderOpenSky(at))
            {
                continue;
            }

            HealthComponent hp = simulation.Entities.GetHealth(target);
            float damage = rules.StrikeDamage(hp.Max);
            if (players.TryGetByEntity(simulation, target, out PlayerState? state))
            {
                playerBlow.StrikeLocked(state, at, hp, damage);
            }
            else
            {
                monsterBlow.StrikeLocked(target, at, hp, damage);
            }
        }
    }
}
