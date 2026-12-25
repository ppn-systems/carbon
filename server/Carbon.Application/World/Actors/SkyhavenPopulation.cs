// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using System;
using System.Collections.Generic;
using Carbon.Maps.Settlements;
using Carbon.Maps.Worlds;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Peoples Skyhaven once: its permanent villagers of <c>skyhaven.json</c> (ADR-050) and then those of
/// <see cref="SettlementCast.Skyhaven"/>. Called only under the world lock.
/// </summary>
internal sealed class SkyhavenPopulation
{
    private readonly VillagerStaffing _staffing;
    private bool _populated;

    public SkyhavenPopulation(VillagerStaffing staffing) => _staffing = staffing ?? throw new ArgumentNullException(nameof(staffing));

    public void Populate()
    {
        if (_populated)
        {
            return;
        }

        _populated = true;
        SettlementOrigin sanctuary = new(0, 0, (byte)VillageStyle.Temperate);
        IReadOnlyList<HandCraftedNpcPlacement> placements = HandCraftedMapCatalog.Skyhaven.Npcs;
        for (int i = 0; i < placements.Count; i++)
        {
            _ = _staffing.TryFill(SettlementCast.Placed(placements[i]), in sanctuary);
        }

        foreach (ref readonly SettlementPost post in SettlementCast.Skyhaven)
        {
            _ = _staffing.TryFill(in post, in sanctuary);
        }
    }
}
