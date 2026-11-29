// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Combat;

/// <summary>Called when a player's hit kills a monster, before its entity is despawned (loot, experience).</summary>
internal delegate void MonsterKilledHandler(PlayerState attacker, ulong monsterNetworkId, Vector2 position);
