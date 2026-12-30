// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Called when a player's hit damages a monster (including killing blows), before kill/despawn handling.</summary>
internal delegate void MonsterDamagedHandler(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled);
