// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The part of a reload that changes what characters are made of: needs, races and progression. Meals in progress move to
/// the new food catalog. Players keep their needs values and wallet caps. Call under the world lock.
/// </summary>
internal sealed class CharacterReload(NeedsService needs, WorldTables tables, PlayerRegistry players, DerivedStats derived)
{
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        needs.Reconfigure(snapshot.NeedsConfig, snapshot.FoodCatalog);
        if (snapshot.Races is { } races)
        {
            tables.SwapRaces(races);
            foreach (PlayerState player in players.Values)
            {
                player.RaceModifiers = races.GetStatModifiers(player.SourceCharacter.Look);
                derived.Recompute(player);
                player.IsStatsDirty = true;
            }
        }

        derived.Reconfigure(snapshot.Progression, players.Values);
    }
}
