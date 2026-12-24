// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Progression.Characters;

namespace Carbon.Application.World.Hosting;

/// <summary>Lands a fighter's blow on a duel or arena opponent. Call under the world lock.</summary>
internal interface IDuelStrikes
{
    /// <summary>Strikes <paramref name="defender"/>; false when the two are not fighting or nothing landed.</summary>
    bool Strike(
        PlayerState attacker,
        PlayerState defender,
        Vector2 attackerPos,
        Vector2 aimDir,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind);
}
