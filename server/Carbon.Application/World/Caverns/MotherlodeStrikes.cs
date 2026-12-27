// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// What a blow that damaged a motherlode brings (ADR-194 D8 to D10): the striker joins the crew of the stage; a stage
/// that breaks pays each of the crew, the second and third call a pack, and the last has the lode come back in its time.
/// Call under the world lock.
/// </summary>
internal sealed class MotherlodeStrikes(
    ChunkWorld2D chunkWorld,
    PlayerRegistry players,
    MotherlodeCrews crews,
    MotherlodePayout payout,
    MotherlodePacks packs,
    MotherlodeRegrowth regrowth) : IMotherlodeBlows
{
    private readonly List<Guid> _crew = [];

    /// <summary>A blow took durability off the lode on a tile.</summary>
    /// <param name="state">Who struck.</param>
    /// <param name="tileX">The lode's tile.</param>
    /// <param name="tileY">The lode's tile.</param>
    /// <param name="before">The lode before the blow.</param>
    /// <param name="after">The lode after it.</param>
    public void Struck(PlayerState state, int tileX, int tileY, in MapProp before, in MapProp after)
    {
        crews.Join((tileX, tileY), state.SourceCharacter.Id);
        float whole = before.Destructibility.MaxDurability;
        int was = MotherlodeStages.Broken(before.Destructibility.CurrentDurability, whole);
        int now = after.Destructibility.IsDestroyed ? MotherlodeStages.Count : MotherlodeStages.Broken(after.Destructibility.CurrentDurability, whole);
        if (now <= was)
        {
            return;
        }

        crews.Take((tileX, tileY), _crew);
        this.Pay(tileX, tileY, was, now);
        // A blow that destroys the mass calls no pack.
        int woken = after.Destructibility.IsDestroyed ? 0 : MotherlodePackRules.PacksBetween(was, now);
        for (int i = 0; i < woken; i++)
        {
            packs.Call(tileX, tileY, _crew.Count, state.Entity);
        }

        if (after.Destructibility.IsDestroyed)
        {
            regrowth.Schedule(tileX, tileY);
        }
    }

    /// <summary>The lode on a tile was cleared by Creative Mode: nobody is paid, and it comes back in its time.</summary>
    public void Cleared(int tileX, int tileY)
    {
        crews.Take((tileX, tileY), _crew);
        regrowth.Schedule(tileX, tileY);
    }

    private void Pay(int tileX, int tileY, int was, int now)
    {
        if (chunkWorld.Generator is not ICavernPocketSites sites ||
            !MotherlodeSites.TryGetAt(sites, tileX, tileY, out MotherlodeSite? site))
        {
            return;
        }

        for (int i = 0; i < _crew.Count; i++)
        {
            if (players.FindByCharacter(_crew[i]) is not { } member)
            {
                continue;
            }

            for (int stage = was + 1; stage <= now; stage++)
            {
                payout.Pay(member, site.Ore, tileX, tileY, stage);
            }
        }
    }
}
