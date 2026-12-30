// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Characters;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Simulation.ECS;

namespace Carbon.Desktop.Abstractions.World.Ports;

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

    /// <summary>Gets the local player's hunger and rest.</summary>
    INeedsView Needs { get; }

    /// <summary>
    /// Gets the cosiness level (1..3) of the closed room the local player stands in; 0 outdoors, in an undecorated room
    /// or in another owner's room (ADR-092).
    /// </summary>
    byte LocalPlayerCosinessLevel => 0;

    /// <summary>Gets the waits of the local player's skills and the lock they share.</summary>
    ISkillWaitsView Waits { get; }

    /// <summary>Gets persisted character progression traits bitmask.</summary>
    CharacterTraits LocalCharacterTraits { get; }

    /// <summary>Gets whether the local player is currently in Creative Mode (ADR-078).</summary>
    bool IsLocalPlayerCreative => (this.LocalCharacterTraits & CharacterTraits.CreativeMode) != 0;

    /// <summary>
    /// Gets whether the local player flies with no-clip: in Creative Mode (ADR-078), or looking on (ADR-202).
    /// </summary>
    bool IsLocalPlayerFlying =>
        this.Death.IsLookingOn ||
        (this.LocalCharacterTraits & (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying)) ==
        (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying);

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

    /// <summary>Gets what the character has grown into, and the requests that change it.</summary>
    IHeroGrowth Growth { get; }

    /// <summary>Gets how the local player is posed right now.</summary>
    IHeroPose Pose { get; }

    /// <summary>Gets the death feature.</summary>
    IDeathSession Death { get; }
}
