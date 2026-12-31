// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Economy.Loot;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>
/// Pays the claims of the players one world has, once per character and turn. A player who is in any world keeps the claim
/// until one can pay; only an absent one runs out of the offline window, which the Overworld watches
/// (<paramref name="expiresAbsent"/>). Call under the world lock.
/// </summary>
internal sealed class WorldBossClaimService(
    BossClaimBoard board,
    PlayerRegistry players,
    WorldTables tables,
    TimeProvider time,
    WorldBossPayability payability,
    WorldBossShare share,
    bool expiresAbsent)
{
    public void PayLocked()
    {
        if (tables is not { WorldBoss: { } table, HunterIncome: { } income, Prices: { } prices })
        {
            return;
        }

        // One at a time: a claim leaves the board under its lock and is paid after the lock is released.
        while (this.TryTake(table, income, out WorldBossDue due))
        {
            share.PayLocked(table, prices, in due);
        }
    }

    // Takes the next claim this world can pay now. What cannot be paid stays, with the offline window anew.
    private bool TryTake(WorldBossTable table, HunterIncome income, [NotNullWhen(true)] out WorldBossDue due)
    {
        lock (board.Gate)
        {
            List<BossClaim> claims = board.Claims;
            long now = claims.Count == 0 ? 0L : time.GetUtcNow().ToUnixTimeSeconds();
            for (int i = claims.Count - 1; i >= 0; i--)
            {
                BossClaim claim = claims[i];
                PlayerState? state = players.FindByCharacter(claim.CharacterId);
                if (state is null)
                {
                    if (expiresAbsent && now > claim.ExpiresUnixSeconds)
                    {
                        claims.RemoveAt(i);
                    }
                }
                else if (payability.TryPriceLocked(table, income, state, claim, out int stage, out double budget, out bool told))
                {
                    claims.RemoveAt(i);
                    due = new WorldBossDue(state, claim, stage, budget);
                    return true;
                }
                else
                {
                    claims[i] = claim with { ExpiresUnixSeconds = now + table.Settings.OfflineClaimSeconds, Told = told };
                }
            }
        }

        due = default;
        return false;
    }
}
