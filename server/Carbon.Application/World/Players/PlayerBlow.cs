// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players;

/// <summary>One blow of a player, as it is about to land.</summary>
/// <param name="From">Where it is struck from.</param>
/// <param name="Aim">The way it pushes whoever survives it.</param>
/// <param name="Damage">Its damage before what the target takes off.</param>
/// <param name="IsCritical">Whether it is a critical hit.</param>
/// <param name="KnockbackSpeed">How fast it pushes; 0 not at all.</param>
/// <param name="IsWeaponStrike">Whether a weapon deals it (a swing or a weapon shot, not a skill), so its enchants run (ADR-052).</param>
/// <param name="StrikerNetworkId">Who is seen to hit, when that is not the player (ADR-104); 0 for the player.</param>
/// <param name="LeavesOneHealth">Whether it never kills, whatever scales it.</param>
internal readonly record struct PlayerBlow(
    Vector2 From,
    Vector2 Aim,
    float Damage,
    bool IsCritical,
    float KnockbackSpeed,
    bool IsWeaponStrike = false,
    ulong StrikerNetworkId = 0UL,
    bool LeavesOneHealth = false);
