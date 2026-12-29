// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Economy.Treasure;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>The gold of a sea chest, thrown out among those at the place (ADR-211 D5). Call under the world lock.</summary>
internal sealed class SeaGoldBurst(
    ClaimedThrows throws,
    PlayerRegistry players,
    WorldSimulation simulation,
    float tileSize)
{
    // Tiles beyond the leash within which a player is paid.
    private const int FightMarginTiles = 8;

    // A toss of the gold of one fighter beside the next.
    private const float PileSpread = 18f;

    // The gold bursts out of the chest, one pile for each player at the place.
    public void Pay(long gold, Vector2 chest, SeaPlaceEntry settings)
    {
        float reach = (settings.LeashTiles + FightMarginTiles) * tileSize;
        List<PlayerState> near = [];
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, chest) <= reach * reach)
            {
                near.Add(state);
            }
        }

        for (int i = 0; i < near.Count; i++)
        {
            long share = (gold / near.Count) + (i < gold % near.Count ? 1 : 0);
            if (share <= 0)
            {
                continue;
            }

            LootClaim claim = throws.ClaimOfKill(near[i].Session);
            Vector2 toss = new((i - ((near.Count - 1) * 0.5f)) * PileSpread, PileSpread);
            throws.Pile(chest, toss, CurrencyKind.Gold, share, in claim, CurrencyReason.Treasure);
        }
    }
}
