// Copyright (c) 2026 PPN Systems. All rights reserved.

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
}
