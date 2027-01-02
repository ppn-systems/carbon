// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.App.Abstractions.World.Views;

/// <summary>
/// Render-friendly snapshot of another player or NPC replicated into the local Area of Interest.
/// </summary>
/// <param name="NetworkId">Authoritative network ID.</param>
/// <param name="Kind">Entity kind.</param>
/// <param name="Name">Display name.</param>
/// <param name="Position">Latest smoothed world position.</param>
/// <param name="Velocity">Latest linear velocity.</param>
/// <param name="Radius">Collider radius in world units.</param>
/// <param name="CurrentHealth">Current health points.</param>
/// <param name="MaxHealth">Maximum health points.</param>
/// <param name="ArchetypeId">Monster, NPC or item archetype ID (0 for players).</param>
/// <param name="FacingDirection">Normalized facing direction vector.</param>
/// <param name="AttackAnimRemaining">Remaining attack animation seconds (&gt; 0 while attacking).</param>
/// <param name="AttackAnimDuration">Total attack animation duration in seconds.</param>
/// <param name="HitFlashRemaining">Remaining white damage flash duration in seconds.</param>
/// <param name="EquippedHeadId">Equipped head armor item ID (0 when none).</param>
/// <param name="EquippedChestId">Equipped chest armor item ID (0 when none).</param>
/// <param name="EquippedLegsId">Equipped leg armor item ID (0 when none).</param>
/// <param name="EquippedFeetId">Equipped footwear armor item ID (0 when none).</param>
/// <param name="EquippedWeaponId">Active held weapon or tool item ID.</param>
/// <param name="Level">Entity display level.</param>
/// <param name="LootCount">Stack quantity when representing a ground loot drop.</param>
/// <param name="WeaponUpgradeLevel">Enhancement level (<c>0..10</c>) of the equipped weapon or loot drop.</param>
/// <param name="ActiveActionKind">Current attack or skill action kind being animated.</param>
/// <param name="Attack">Server-announced monster attack phase (inactive by default).</param>
/// <param name="LootCurrency">For a ground loot drop: an item stack, or a gold or diamond pile of <c>LootCount</c> (ADR-019).</param>
/// <param name="IsLootLocked">Whether a ground loot drop is still reserved for another player (ADR-019).</param>
/// <param name="ComboStep">Combo step of the current swing (see <see cref="AttackComboCounter"/>).</param>
/// <param name="Look">A player's race, body type and option choices (ADR-042); default for other kinds.</param>
/// <param name="Rank">Replicated monster elite/boss rank (ADR-048).</param>
/// <param name="JumpHeight">Replicated vertical airborne height offset above ground (ADR-049).</param>
/// <param name="SpawnAgeSeconds">Seconds since this entity first appeared in the Area of Interest; drives the spawn fade-in. Infinity means fully settled.</param>
/// <param name="ArmorFx">Forge level and packed enchant glow of each worn armour piece of a player (ADR-055).</param>
/// <param name="WeaponEnchantLines">Packed <c>EnchantGlow</c> (line count and dominant category) of the equipped weapon or loot drop, for its enchant aura.</param>
/// <param name="VisualEffects">Replicated status effects and rare spawn traits (ADR-067).</param>
/// <param name="Power">Replicated player Power (SM, ADR-080).</param>
/// <param name="ImpactDistance">How far along the facing the running ground skill lands; 0 for any other swing.</param>
/// <param name="ArrivalSeconds">Age of the arrival a monster is playing (ADR-134); infinity when it plays none.</param>
/// <param name="EmergeSeconds">Seconds since a monster began to show itself out of hiding (ADR-227); infinity when it did not.</param>
/// <param name="ActItemId">The item another player's act was done with; 0 for none.</param>
/// <param name="Posture">What a standing pet is doing.</param>
/// <param name="Cast">What another player was last seen to do with a line (ADR-153).</param>
/// <param name="SilentAct">Whether the act shown is one that is not heard: a passive skill read from its scroll.</param>
/// <param name="IsHostile">Whether this shot can hurt the own hero, as the server said; its drawing is edged.</param>
/// <param name="Rest">How another player rests and how far their figure is into a bed (ADR-206).</param>
public readonly record struct RemoteEntityView(
    ulong NetworkId,
    EntityKind Kind,
    string Name,
    Vector2 Position,
    Vector2 Velocity,
    float Radius,
    float CurrentHealth,
    float MaxHealth,
    ushort ArchetypeId = 0,
    Vector2 FacingDirection = default,
    float AttackAnimRemaining = 0f,
    float AttackAnimDuration = 0.30f,
    float HitFlashRemaining = 0f,
    ushort EquippedHeadId = 0,
    ushort EquippedChestId = 0,
    ushort EquippedLegsId = 0,
    ushort EquippedFeetId = 0,
    ushort EquippedWeaponId = 0,
    ushort Level = 1,
    int LootCount = 0,
    byte WeaponUpgradeLevel = 0,
    ActionAnimationKind ActiveActionKind = ActionAnimationKind.None,
    AttackPhaseView Attack = default,
    LootCurrency LootCurrency = LootCurrency.None,
    bool IsLootLocked = false,
    byte ComboStep = 0,
    CharacterLook Look = default,
    MonsterRank Rank = MonsterRank.Normal,
    float JumpHeight = 0f,
    float SpawnAgeSeconds = float.PositiveInfinity,
    byte WeaponEnchantLines = 0,
    ArmorVfx ArmorFx = default,
    ActorVisualEffectMask VisualEffects = ActorVisualEffectMask.None,
    ulong Power = 100UL,
    float ImpactDistance = 0f,
    float ArrivalSeconds = float.PositiveInfinity,
    ushort ActItemId = 0,
    PetPosture Posture = default,
    RemoteCast Cast = default,
    bool SilentAct = false,
    bool IsHostile = false,
    RestPicture Rest = default,
    float EmergeSeconds = float.PositiveInfinity);
