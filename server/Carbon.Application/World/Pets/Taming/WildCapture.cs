// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>Takes a tamed beast out of the wild and counts the deed. Call under the world lock.</summary>
internal sealed class WildCapture(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, PlayerDeeds deeds)
{
    public void TakeLocked(PlayerState tamer, in TameFind find)
    {
        // A tamed monster leaves no loot, no experience and no kill behind.
        _ = actorsByNetworkId.Remove(find.NetworkId);
        simulation.DespawnEntity(find.Target);
        deeds.RecordQuestDeed(tamer, PlayerDeed.Tame, 0U);
    }
}
