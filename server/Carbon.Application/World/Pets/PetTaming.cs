// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Deeds;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Random;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>Offers the taming bait to a wild beast (ADR-104 D1). Call under the world lock.</summary>
internal sealed class PetTaming
{
    private readonly PetRules? _rules;
    private readonly TameSearch _search;
    private readonly PetBag _bag;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly GameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly PlayerDeeds _deeds;
    private readonly ICharacterChanges _changes;
    private readonly bool _isArenaWorld;

    public PetTaming(
        PetRules? rules,
        TameSearch search,
        PetBag bag,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        GameplayEntropy entropy,
        IWorldClock clock,
        PlayerDeeds deeds,
        ICharacterChanges changes,
        bool isArenaWorld)
    {
        _rules = rules;
        _search = search;
        _bag = bag;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _entropy = entropy;
        _clock = clock;
        _deeds = deeds;
        _changes = changes;
        _isArenaWorld = isArenaWorld;
    }

    /// <summary>
    /// Offers the bait in hand to the nearest wild beast in reach. A treat leaves the bag only when the chance is rolled.
    /// </summary>
    /// <returns>Whether <paramref name="itemId"/> is the taming bait.</returns>
    public bool TryUseTreatLocked(PlayerState state, uint itemId)
    {
        if (_rules is not { } rules || itemId != rules.Settings.TreatItem)
        {
            return false;
        }

        PetNews news = state.Companion.News;
        news.Stir();
        if (_isArenaWorld || state.Bout is not null || _bag.IsLocked(state))
        {
            news.Tell(PetResult.NotHere);
            return true;
        }

        if (state.Pets.Count >= PetRoster.Capacity)
        {
            news.Tell(PetResult.StableFull);
            return true;
        }

        TameFind find = _search.FindLocked(state, rules);
        if (!find.Target.IsValid)
        {
            news.Tell(find.Refusal);
            return true;
        }

        if (!_bag.TryTakeOne(state, state.Session.SelectedHotbarSlot))
        {
            news.Tell(PetResult.NoTarget);
            return true;
        }

        DeterministicRandom rng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.PetTaming, _clock.CurrentTick, state.Session.PlayerNetworkId);
        if (rng.NextFloat() < rules.TameChance(state.Pets.MissesOf(find.Species)) && state.Pets.TryAdd(find.Species))
        {
            // A tamed monster leaves no loot, no experience and no kill behind.
            _ = _actorsByNetworkId.Remove(find.NetworkId);
            _simulation.DespawnEntity(find.Target);
            news.Tell(PetResult.Tamed);
            _deeds.RecordQuestDeed(state, PlayerDeed.Tame, 0U);
        }
        else
        {
            state.Pets.AddMiss(find.Species);
            news.Tell(PetResult.Missed);
        }

        _changes.MarkDirty(state, inventoryChanged: true);
        return true;
    }
}
