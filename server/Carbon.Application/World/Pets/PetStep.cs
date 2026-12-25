// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>The pets' step of the fixed tick: the order in which each job has its turn. Call under the world lock.</summary>
internal sealed class PetStep
{
    private readonly PetRules? _rules;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly PetKeeper _keeper;
    private readonly PetUpkeep _upkeep;
    private readonly PetFight _fight;
    private readonly PetTraits _traits;
    private readonly PetStatusReport _status;

    public PetStep(
        PetRules? rules,
        PlayerRegistry players,
        WorldSimulation simulation,
        PetKeeper keeper,
        PetUpkeep upkeep,
        PetFight fight,
        PetTraits traits,
        PetStatusReport status)
    {
        _rules = rules;
        _players = players;
        _simulation = simulation;
        _keeper = keeper;
        _upkeep = upkeep;
        _fight = fight;
        _traits = traits;
        _status = status;
    }

    public void StepLocked(float dt)
    {
        if (_rules is not { } rules)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if ((state.Pets.Count > 0 || state.Companion.News.IsDue || state.Companion.Body.IsOut) &&
                _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity))
            {
                this.StepOwnerLocked(state, rules, dt);
            }
        }
    }

    private void StepOwnerLocked(PlayerState owner, PetRules rules, float dt)
    {
        PetRecord? pet = owner.Pets.Active;
        if (_keeper.SettleLocked(owner, rules, pet))
        {
            _upkeep.StarveLocked(owner, rules, pet!, dt);
            if (!_fight.StepLocked(owner, rules, pet!))
            {
                _upkeep.RestLocked(owner, rules, pet!);
            }

            // The fight may have knocked it out.
            if (owner.Companion.Body.IsOut)
            {
                _traits.StepLocked(owner, rules, pet!, _simulation.Entities.GetTransform(owner.Entity).Position);
            }
        }

        if (owner.Companion.News.IsDue)
        {
            _status.QueueLocked(owner, rules);
        }
    }
}
