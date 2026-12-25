// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets;

/// <summary>What a following pet learns from its owner's kills (ADR-104 D4). Call under the world lock.</summary>
internal sealed class PetGrowth
{
    private readonly PetRules? _rules;
    private readonly ICharacterChanges _changes;

    public PetGrowth(PetRules? rules, ICharacterChanges changes)
    {
        _rules = rules;
        _changes = changes;
    }

    /// <summary>A kill credited to the owner, by either of them, teaches the pet; the owner's share is untouched.</summary>
    public void NoteKillLocked(PlayerState owner, int monsterLevel)
    {
        PetNews news = owner.Companion.News;
        if (_rules is not { } rules || owner.Pets.Active is not { IsStarving: false } pet || news.Presence != PetPresence.Following)
        {
            return;
        }

        if (pet.Grow((uint)Math.Max(0, rules.Settings.KillExperience + monsterLevel), rules) > 0)
        {
            news.Tell(PetResult.LevelUp);
        }

        news.Stir();
        _changes.MarkDirty(owner, inventoryChanged: false);
    }
}
