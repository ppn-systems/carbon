// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>Who monsters are after, as far as a player who falls goes. Call under the world lock.</summary>
internal sealed class MonsterAggro(WorldSimulation simulation, uint monsterLayer)
{
    private const float ForgetRadius = 480f;

    private readonly Entity[] _nearby = new Entity[32];

    /// <summary>Monsters around <paramref name="deathPos"/> forget <paramref name="victim"/>.</summary>
    public void Drop(Entity victim, Vector2 deathPos)
    {
        simulation.Overlaps.Circle(deathPos, ForgetRadius, _nearby, out int count, monsterLayer);

        for (int i = 0; i < count; i++)
        {
            EnemyLoss.Forget(simulation.Entities, _nearby[i], victim);
        }
    }
}
