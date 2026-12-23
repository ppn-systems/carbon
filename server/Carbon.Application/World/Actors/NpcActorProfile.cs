// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pets;
using System.Numerics;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Actors;

/// <summary>What the server knows about a replicated NPC or monster: identity, home, stats and reward.</summary>
internal readonly record struct NpcActorProfile(
    EntityKind Kind,
    ushort ArchetypeId,
    string Name,
    ushort Level,
    Vector2 HomePos,
    float MaxHealth,
    float MoveSpeed,
    float Radius,
    float AttackDamage,
    uint WindupTicks,
    ulong ExperienceReward,
    float AttackRange = 44f,
    string? LootTableId = null,
    float PatrolRadius = 64f,
    string? TraderProfileId = null,
    ulong TraderKey = 0UL,
    byte TraderStyle = 0,
    MonsterRank Rank = MonsterRank.Normal,
    ushort HeadId = 0,
    ushort ChestId = 0,
    ushort LegsId = 0,
    ushort FeetId = 0,
    ushort WeaponId = 0,
    byte WeaponUpgrade = 0,
    ulong GrantedBaseExperience = 0UL,
    float PendingExperienceFraction = 0f,
    bool IsBattleMonster = false,
    long DepartsAtUnixSeconds = 0L)
{
    /// <summary>Gets the record of who fought this monster, kept only for a tameable one (ADR-104).</summary>
    public TameClaim? Tame { get; init; }

    /// <summary>Gets the immutable conservation snapshot of remaining monster base experience.</summary>
    internal ExperiencePoolState ExperiencePool => new(this.ExperienceReward, this.GrantedBaseExperience, this.PendingExperienceFraction);

    /// <summary>Returns a copy with updated granted/pending base experience fields.</summary>
    internal NpcActorProfile WithExperiencePool(ExperiencePoolState pool) =>
        this with
        {
            GrantedBaseExperience = pool.GrantedBase,
            PendingExperienceFraction = pool.PendingFraction,
        };
}
