// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players.Activities;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.StatusEffects;

/// <summary>A monster's blow that a player survived, as the effects it may leave see it.</summary>
/// <param name="Victim">The entity that stands for the player.</param>
/// <param name="VictimNetworkId">Its network id.</param>
/// <param name="Attacker">The monster, or <see cref="Entity.Null"/> when it is gone.</param>
/// <param name="AttackerNetworkId">The monster's network id.</param>
/// <param name="Dealt">The damage dealt after mitigation.</param>
/// <param name="VictimMaxHealth">The player's maximum health.</param>
/// <param name="Tick">The tick of the hit, which keys the rolls.</param>
/// <param name="IsNight">Whether the night raises the level of a proc.</param>
/// <param name="Ward">The player's ward lines.</param>
/// <param name="Blow">What the attack was.</param>
internal readonly record struct LandedMonsterHit(
    Entity Victim,
    ulong VictimNetworkId,
    Entity Attacker,
    ulong AttackerNetworkId,
    float Dealt,
    float VictimMaxHealth,
    ulong Tick,
    bool IsNight,
    StatusDurationWard Ward,
    MonsterBlow Blow);
