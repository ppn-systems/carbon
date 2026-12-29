// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// A same-level kill during an event may also drop that event's token, rolled from the secret key (ADR-109 D2). Call under
/// the world lock.
/// </summary>
internal sealed class TokenDrop(
    SeasonNow now,
    WorldTables tables,
    GameplayEntropy entropy,
    GroundLootService groundLoot,
    IWorldClock clock,
    ushort tickRate)
{
    public void TryDropLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position)
    {
        SeasonKind season = now.Current();
        if (season == SeasonKind.None || tables is not { Seasons: { } calendar, Festivals: { } festivals } ||
            festivals.Get(season) is not { } festival || !calendar.CountsForToken(meta.Level, attackerStage))
        {
            return;
        }

        DeterministicRandom random = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.SeasonToken, clock.CurrentTick, monsterNetworkId);
        if (!calendar.DropsToken(random.NextFloat()))
        {
            return;
        }

        LootClaim claim = LootClaim.ForKill(
            tables.GroundLoot,
            attacker.SourceCharacter.Id,
            attacker.Session.PlayerNetworkId,
            clock.CurrentTick,
            tickRate);
        ItemSlot token = new(festival.TokenItemId, 1);
        groundLoot.SpawnThrown(position, new Vector2(10f, 8f), in token, in claim);
    }
}
