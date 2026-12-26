// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Bounties;

/// <summary>Drops at the claimant's feet what their bag cannot hold, as theirs.</summary>
internal sealed class BountyRewardDrop(WorldSimulation simulation, GroundLootService groundLoot)
{
    public void DropLocked(PlayerState owner, in ItemSlot item)
    {
        if (simulation.Entities.HasTransform(owner.Entity))
        {
            groundLoot.SpawnReward(
                simulation.Entities.GetTransform(owner.Entity).Position, in item, owner.SourceCharacter.Id, owner.Session.PlayerNetworkId);
        }
    }
}
