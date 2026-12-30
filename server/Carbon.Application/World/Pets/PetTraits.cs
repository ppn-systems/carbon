// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Pets;

/// <summary>What a following pet does of its own kind, each at its own pace (ADR-104 D4). Call under the world lock.</summary>
internal sealed class PetTraits
{
    private readonly PetFetch _fetch;
    private readonly PetLookout _lookout;
    private readonly PetDistraction _distraction;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetTraits(PetFetch fetch, PetLookout lookout, PetDistraction distraction, IWorldClock clock, ushort tickRate)
    {
        _fetch = fetch;
        _lookout = lookout;
        _distraction = distraction;
        _clock = clock;
        _tickRate = tickRate;
    }

    public void StepLocked(PlayerState owner, PetRules rules, PetRecord pet, Vector2 ownerPosition)
    {
        PetCompanion companion = owner.Companion;
        _distraction.ExpireLocked(companion, owner.Entity);
        if (!rules.TryGetTrait(pet.Species, out PetTrait trait))
        {
            return;
        }

        bool second = (_clock.CurrentTick % _tickRate) == 0UL;
        switch (trait)
        {
            case PetTrait.Fetch when second && owner.Bout is null:
                _fetch.FetchLocked(owner, ownerPosition);
                break;
            case PetTrait.Warn when second:
                _lookout.WarnLocked(companion.News, ownerPosition);
                break;
            case PetTrait.Prospect when (_clock.CurrentTick % SimulationTicks.Whole(PetHabits.ProspectSeconds, _tickRate)) == 0UL:
                _lookout.ProspectLocked(companion.News, ownerPosition);
                break;
            case PetTrait.Distract:
                _distraction.TryStartLocked(companion);
                break;
            case PetTrait.None or PetTrait.Fetch or PetTrait.Warn or PetTrait.Glow or PetTrait.Slow or PetTrait.Prospect:
            default:
                break;
        }
    }
}
