// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>Offers the taming bait to a wild beast (ADR-104 D1). Call under the world lock.</summary>
internal sealed class PetTaming
{
    private readonly PetRules? _rules;
    private readonly TameSearch _search;
    private readonly PetBag _bag;
    private readonly TameRoll _roll;
    private readonly WildCapture _capture;
    private readonly ICharacterChanges _changes;
    private readonly bool _isArenaWorld;

    public PetTaming(
        PetRules? rules,
        TameSearch search,
        PetBag bag,
        TameRoll roll,
        WildCapture capture,
        ICharacterChanges changes,
        bool isArenaWorld)
    {
        _rules = rules;
        _search = search;
        _bag = bag;
        _roll = roll;
        _capture = capture;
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

        if (_roll.Roll(state.Session.PlayerNetworkId) < rules.TameChance(state.Pets.MissesOf(find.Species)) && state.Pets.TryAdd(find.Species))
        {
            news.Tell(PetResult.Tamed);
            _capture.TakeLocked(state, in find);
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
