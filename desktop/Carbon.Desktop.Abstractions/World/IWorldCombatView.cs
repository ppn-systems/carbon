// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Simulation.ECS;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Read-only actor vitals, progression, skills, status effects, combat state, and transient combat feedback query port (ISP).
/// </summary>
public interface IWorldCombatView
{
    /// <summary>Gets the session's server-synced character progression config (<c>progression.json</c>).</summary>
    SyncedProgressionConfig Progression { get; }

    /// <summary>Gets the session's server-synced skill book registry (<c>skills.json</c>, ADR-069).</summary>
    SyncedSkillCatalog Skills { get; }

    /// <summary>Gets the session's server-synced monster definitions (<c>monsters.json</c>, ADR-079).</summary>
    SyncedMonsterCatalog Monsters => s_emptyMonsters;

    private static readonly SyncedMonsterCatalog s_emptyMonsters = new();

    /// <summary>Gets the local player's ECS entity handle.</summary>
    Entity LocalPlayer { get; }

    /// <summary>Gets the local player's current health.</summary>
    float LocalPlayerHealth { get; }

    /// <summary>Gets the local player's maximum health.</summary>
    float LocalPlayerMaxHealth { get; }

    /// <summary>Gets the local player's uncapped Power (SM, ADR-080).</summary>
    ulong LocalPlayerPower { get; }

    /// <summary>Gets the local player's spendable Potential (TN, ADR-080).</summary>
    ulong LocalPlayerPotential { get; }

    /// <summary>Gets current mana points.</summary>
    float LocalPlayerMana { get; }

    /// <summary>Gets derived maximum mana points.</summary>
    float LocalPlayerMaxMana { get; }

    /// <summary>Gets current stamina points.</summary>
    float LocalPlayerStamina { get; }

    /// <summary>Gets derived maximum stamina points.</summary>
    float LocalPlayerMaxStamina { get; }

    /// <summary>Gets whether the local player is exhausted: no stamina actions and no sprint until the pool recovers (ADR-033).</summary>
    bool LocalPlayerStaminaExhausted { get; }

    /// <summary>Gets the stamina bar flash after a refused action, from 1 (just refused) down to 0.</summary>
    float LocalPlayerStaminaFlash { get; }

    /// <summary>Gets the local player's food level (hunger meter).</summary>
    float LocalPlayerFood { get; }

    /// <summary>Gets the local player's food capacity.</summary>
    float LocalPlayerMaxFood { get; }

    /// <summary>Gets the hunger state: <c>0</c>=Fed, <c>1</c>=Hungry, <c>2</c>=UrgentlyHungry, <c>3</c>=Starving.</summary>
    byte LocalPlayerHungerState { get; }

    /// <summary>Gets a value indicating whether the local player has food poisoning.</summary>
    bool LocalPlayerFoodPoisoned { get; }

    /// <summary>Gets the progress of the meal being eaten (<c>0..1</c>), or a negative value when not eating.</summary>
    float LocalPlayerEatProgress { get; }

    /// <summary>Gets the local player's rest level (ADR-018).</summary>
    float LocalPlayerRest { get; }

    /// <summary>Gets the local player's rest capacity.</summary>
    float LocalPlayerMaxRest { get; }

    /// <summary>Gets the rest state: <c>0</c>=Rested, <c>1</c>=Tired, <c>2</c>=VeryTired, <c>3</c>=Exhausted.</summary>
    byte LocalPlayerRestState { get; }

    /// <summary>Gets how the local player is resting.</summary>
    RestMode LocalPlayerRestMode { get; }

    /// <summary>
    /// Gets the cosiness level (1..3) of the closed room the local player stands in; 0 outdoors, in an undecorated room
    /// or in another owner's room (ADR-092).
    /// </summary>
    byte LocalPlayerCosinessLevel => 0;

    /// <summary>Gets remaining cooldown in seconds for active skill <paramref name="skillId"/>.</summary>
    float GetSkillCooldown(ushort skillId);

    /// <summary>Gets the remaining shared cast-lock time in seconds blocking other skills and basic attacks (ADR-048).</summary>
    float SkillActionLockRemaining => 0f;

    /// <summary>Gets the total duration of the active shared cast lock in seconds for HUD progress sweep.</summary>
    float SkillActionLockDuration => 0f;

    /// <summary>Gets the character's persisted archetype class.</summary>
    HeroArchetypeClass LocalPlayerClass { get; }

    /// <summary>Gets persisted character progression traits bitmask.</summary>
    CharacterTraits LocalCharacterTraits { get; }

    /// <summary>Gets whether the local player is currently in Creative Mode (ADR-078).</summary>
    bool IsLocalPlayerCreative => (this.LocalCharacterTraits & CharacterTraits.CreativeMode) != 0;

    /// <summary>Gets whether the local player is currently flying with no-clip in Creative Mode (ADR-078).</summary>
    bool IsLocalPlayerCreativeFlying =>
        (this.LocalCharacterTraits & (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying)) ==
        (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying);

    /// <summary>Gets the unlocked skill bitmask.</summary>
    CharacterSkillMask LocalUnlockedSkillMask { get; }

    /// <summary>Gets the skill ID currently undergoing timed training at a Skill Master NPC, or <c>0</c>.</summary>
    ushort LocalTrainingSkillId => 0;

    /// <summary>Gets the target rank of the active timed skill training, or <c>0</c>.</summary>
    byte LocalTrainingTargetRank => 0;

    /// <summary>Gets the UTC finish timestamp in milliseconds of the active timed skill training, or <c>0</c>.</summary>
    long LocalTrainingFinishUtcMs => 0L;

    /// <summary>Gets allocated upgrade steps for <paramref name="attribute"/>.</summary>
    uint GetAttributePoints(PrimaryAttributeId attribute);

    /// <summary>Gets learned mastery rank (<c>0</c>=locked, <c>1..MaxRank</c>=learned) for <paramref name="skillId"/>.</summary>
    byte GetSkillRank(ushort skillId);

    /// <summary>Gets the normalized direction vector of the most recent swing/attack.</summary>
    Vector2 LastAttackDirection { get; }

    /// <summary>Gets remaining visual swing arc timer in seconds (&gt; 0 while swinging).</summary>
    float AttackSwingTimer { get; }

    /// <summary>Gets remaining white hit-flash seconds when the local player takes damage.</summary>
    float LocalHitFlashTimer { get; }

    /// <summary>Gets the semantic visual action state for vector rig animation and VFX selection.</summary>
    ActionState CurrentAction { get; }

    /// <summary>
    /// Gets the local player's death while they are dead and waiting to respawn (ADR-031), or <see langword="null"/>
    /// while alive.
    /// </summary>
    DeathView? LocalDeath => null;

    /// <summary>Gets whether a respawn request was sent and the server has not answered it yet.</summary>
    bool IsRespawnPending => false;

    /// <summary>Gets the network ID of the currently tab/click-locked hostile target (<c>0</c> if none).</summary>
    ulong LockedTargetNetworkId { get; }

    /// <summary>
    /// Gets the local player's active status effects (ADR-029), counted down locally between server syncs. Empty when
    /// the player has none or the session has no status effects.
    /// </summary>
    IReadOnlyList<LocalStatusEffect> LocalStatusEffects => [];

    /// <summary>Gets the status effect definitions synced from the server config (ADR-029); empty before the sync.</summary>
    StatusEffectCatalog StatusEffectDefinitions => StatusEffectCatalog.Empty;

    /// <summary>Gets sorted canonical monster identifiers synced from <c>monsters.json</c> (ADR-065).</summary>
    IReadOnlyList<string> MonsterIds => [];

    /// <summary>Gets the localization key of a monster archetype's name, or <see langword="null"/> when unknown.</summary>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <returns>The key, or <see langword="null"/>.</returns>
    string? ResolveMonsterNameKey(ushort archetypeId) => null;

    /// <summary>Gets the seconds left on the red damage vignette (&gt; 0 just after the local player took damage).</summary>
    float LocalDamageVignetteTimer => 0f;

    /// <summary>Gets the local character's race ID from <c>races.json</c> (ADR-042 / ADR-048).</summary>
    ushort LocalPlayerRaceId => 1;

    /// <summary>Copies the 9 active skill bar slot IDs into <paramref name="destination"/> (0 = empty).</summary>
    void CopyEquippedSkillSlots(System.Span<ushort> destination) => destination.Clear();

    /// <summary>Returns the Skill Point cost to upgrade a skill from <paramref name="currentRank"/> to the next rank.</summary>
    int GetSkillUpgradeCost(byte currentRank, bool isPassive = false) => 0;

    /// <summary>Evaluates whether <paramref name="skill"/> can be unlocked or upgraded from <paramref name="currentRank"/>.</summary>
    bool CanUpgradeSkill(Carbon.Progression.Skills.SkillDefinition skill, byte currentRank, out int cost)
    {
        cost = 0;
        return false;
    }
}
