// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>What a blow did to a player who lives through it.</summary>
/// <param name="Target">The entity that stands for the player.</param>
/// <param name="TargetNetworkId">Its network id.</param>
/// <param name="AttackerNetworkId">Who dealt it.</param>
/// <param name="Position">Where it was taken.</param>
/// <param name="Kind">Its damage kind.</param>
/// <param name="Dealt">Health taken after mitigation.</param>
/// <param name="MaxHealth">The player's full health.</param>
internal readonly record struct Wound(
    Entity Target,
    ulong TargetNetworkId,
    ulong AttackerNetworkId,
    Vector2 Position,
    DamageKind Kind,
    float Dealt,
    float MaxHealth);
