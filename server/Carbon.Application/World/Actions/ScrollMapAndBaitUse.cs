// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Treasure;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>
/// The items whose own feature decides what leaves the bag: the taming bait (ADR-104), a treasure map (ADR-088) and a
/// skill scroll. Called only under the world lock.
/// </summary>
internal sealed class ScrollMapAndBaitUse(PetTaming taming, MapUse maps, SkillScrollService scrolls)
{
    private readonly PetTaming _taming = taming ?? throw new ArgumentNullException(nameof(taming));
    private readonly MapUse _maps = maps ?? throw new ArgumentNullException(nameof(maps));
    private readonly SkillScrollService _scrolls = scrolls ?? throw new ArgumentNullException(nameof(scrolls));

    /// <summary>Gets whether the item is a treasure map that does not work in this world.</summary>
    public bool IsOutOfPlace(uint itemId) => _maps.IsOutOfPlace(itemId);

    /// <summary>Uses the item when it is one of these; returns whether it was.</summary>
    public bool TryUse(PlayerState state, ItemArchetype item)
    {
        // A map leaves the bag when a hiding place is found, not here (ADR-088).
        if (_taming.TryUseTreatLocked(state, item.Id) || _maps.TryUseLocked(state, item.Id))
        {
            return true;
        }

        if (item.UnlocksSkillId == 0)
        {
            return false;
        }

        _ = _scrolls.TryLearn(state, item);
        return true;
    }
}
