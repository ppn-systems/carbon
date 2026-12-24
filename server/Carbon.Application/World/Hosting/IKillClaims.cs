// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Which monsters pay through other rules than the ordinary reward. Call under the world lock.</summary>
internal interface IKillClaims
{
    /// <summary>A player struck a monster, so the player's pet knows whom to fight.</summary>
    void NoteBlow(PlayerState attacker, ulong monsterNetworkId);

    /// <summary>Takes a blow the event boss rules count; true when nothing else is paid for it.</summary>
    bool TryTakeBlow(PlayerState attacker, ulong monsterNetworkId, float damage);

    /// <summary>Gets whether hurting the monster pays nothing.</summary>
    bool IsUnpaid(ulong monsterNetworkId);

    /// <summary>Takes the kill of a treasure guard, which pays nothing.</summary>
    bool TryTakeKill(ulong monsterNetworkId);

    /// <summary>Takes the kill of the event boss, which pays through its own path.</summary>
    bool TryTakeBossKill(ulong monsterNetworkId);

    /// <summary>Counts a kill in an arena, which pays nothing.</summary>
    void ArenaKill(Vector2 position);
}
