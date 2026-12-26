// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Host.Tests;

/// <summary>The one way a Host test asks for a world without wandering monsters.</summary>
internal static class TestCreatures
{
    /// <summary>
    /// Returns the shipped creature content with a spawn budget of zero: only bosses, event and battle monsters and the
    /// monsters the test places itself appear.
    /// </summary>
    public static CreatureContent WithoutWanderers()
    {
        CreatureContent loaded = CreatureContent.LoadDefault();
        CreatureContent content = loaded with { Spawning = loaded.Spawning with { PlayerBudget = 0 } };
        return content;
    }

    /// <summary>
    /// Leaves <paramref name="monsterNetworkId"/> as the only monster of <paramref name="world"/>, so a test can fight it
    /// one on one: every other monster is despawned and <paramref name="content"/>, the world's own creature content, stops
    /// spawning.
    /// </summary>
    public static void Isolate(AuthoritativeWorld world, CreatureContent content, ulong monsterNetworkId)
    {
        content.Spawning.PlayerBudget = 0;
        WorldSimulation simulation = world.Simulation;
        Entity[] monsters = new Entity[simulation.Entities.GetPool<MonsterComponent>().EntitySlots.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            monsters[i] = simulation.Entities.GetEntity(simulation.Entities.GetPool<MonsterComponent>().EntitySlots[i]);
        }

        foreach (Entity monster in monsters)
        {
            if (!simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity) || identity.NetworkId != monsterNetworkId)
            {
                simulation.DespawnEntity(monster);
            }
        }
    }
}
