// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>What one owner's pet does in a tick: the order in which each job has its turn. Call under the world lock.</summary>
internal sealed class PetOwnerTurn(
    WorldSimulation simulation,
    PetKeeper keeper,
    PetUpkeep upkeep,
    PetFight fight,
    PetTraits traits,
    PetStatusReport status)
{
    public void StepLocked(PlayerState owner, PetRules rules, float dt)
    {
        PetRecord? pet = owner.Pets.Active;
        if (keeper.SettleLocked(owner, rules, pet))
        {
            upkeep.StarveLocked(owner, rules, pet!, dt);
            if (!fight.StepLocked(owner, rules, pet!))
            {
                upkeep.RestLocked(owner, rules, pet!);
            }

            // The fight may have knocked it out.
            if (owner.Companion.Body.IsOut)
            {
                traits.StepLocked(owner, rules, pet!, simulation.Entities.GetTransform(owner.Entity).Position);
            }
        }

        if (owner.Companion.News.IsDue)
        {
            status.QueueLocked(owner, rules);
        }
    }
}
