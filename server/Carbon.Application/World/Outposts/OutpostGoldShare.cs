// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;

namespace Carbon.Application.World.Outposts;

/// <summary>Shares the gold of an old chest among those who fought (ADR-205 D9). Call under the world lock.</summary>
internal sealed class OutpostGoldShare(ClaimedThrows throws, PlayerRegistry players)
{
    // A toss of the gold of one fighter beside the next.
    private const float PileSpread = 18f;

    /// <summary>The gold bursts out of the chest, one pile for each fighter still in the world.</summary>
    public void Pay(OutpostPlace place, long gold, Vector2 chest)
    {
        List<PlayerState> fighters = [];
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (place.Fighters.Contains(pair.Value.SourceCharacter.Id))
            {
                fighters.Add(pair.Value);
            }
        }

        for (int i = 0; i < fighters.Count; i++)
        {
            long share = (gold / fighters.Count) + (i < gold % fighters.Count ? 1 : 0);
            if (share <= 0)
            {
                continue;
            }

            LootClaim claim = throws.ClaimOfKill(fighters[i].Session);
            Vector2 toss = new((i - ((fighters.Count - 1) * 0.5f)) * PileSpread, PileSpread);
            throws.Pile(chest, toss, CurrencyKind.Gold, share, in claim, CurrencyReason.Outpost);
        }
    }
}
