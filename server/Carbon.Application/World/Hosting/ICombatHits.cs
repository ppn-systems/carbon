// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Hosting;

/// <summary>Stages a blow or a pulse for those who see the place. Call under the world lock.</summary>
internal interface ICombatHits
{
    void QueueHit(Vector2 worldPos, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled, ushort statusEffectId = 0, byte statusEffectLevel = 0);
}
