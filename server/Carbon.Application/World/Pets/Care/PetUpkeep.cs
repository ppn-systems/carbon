// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets.Care;

/// <summary>What following costs a pet and what rest gives back (ADR-104 D5). Call under the world lock.</summary>
internal sealed class PetUpkeep
{
    private readonly PetVitals _vitals;
    private readonly ICharacterChanges _changes;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetUpkeep(PetVitals vitals, ICharacterChanges changes, IWorldClock clock, ushort tickRate)
    {
        _vitals = vitals;
        _changes = changes;
        _clock = clock;
        _tickRate = tickRate;
    }

    public void StarveLocked(PlayerState owner, PetRules rules, PetRecord pet, float dt)
    {
        if (pet.Starve(dt, rules))
        {
            owner.Companion.News.Stir();
            _changes.MarkDirty(owner, inventoryChanged: false);
        }
    }

    /// <summary>A pet that fights nothing heals a little each second.</summary>
    public void RestLocked(PlayerState owner, PetRules rules, PetRecord pet)
    {
        if ((_clock.CurrentTick % _tickRate) == 0UL && pet.TryHealOneSecond())
        {
            _vitals.ShowHealthLocked(owner, rules, pet);
        }
    }
}
