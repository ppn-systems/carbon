// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using Carbon.Progression.Quests;

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>
/// Persisted character record storing world transform, vitals, archetype class, bitmask flags,
/// inventory blob, extensible binary progression payload (<c>attributes + N skills</c>), and wallet balances.
/// </summary>
/// <remarks>
/// <c>Gold</c>, <c>Diamonds</c>, <c>WalletSequence</c> and <c>DiamondPity</c> persist the server-authoritative
/// wallet (ADR-012). <c>NeedsFood</c> and <c>NeedsMalnutrition</c> persist survival
/// needs (ADR-015); a negative <c>NeedsFood</c> means "never saved" and spawns the character fully fed. <c>NeedsRest</c>
/// persists the rest need (ADR-018); a negative value spawns the character fully rested. <c>StatusEffects</c> persists
/// the active status effects marked <c>persist</c> as <c>key:remainingMs:stacks</c> entries joined by <c>;</c> (ADR-029 D8).
/// <c>Look</c> is the structured appearance (race, body type, option choices) validated against <c>races.json</c> on
/// create (ADR-042). <c>Home</c> is the bed slept in last (ADR-139). <c>Pets</c> is the stable and the chosen pet (ADR-104 D8), saved with the bag a treat came from.
/// <c>LifeEndedOnDay</c> is the world day a one-life character died on, 0 while it lives (ADR-202 D10); the store only
/// ever writes it once.
/// The other members above are trailing optional members so existing call sites keep compiling.
/// </remarks>
public sealed record CharacterRecord(
    Guid Id,
    Guid AccountId,
    string Name,
    ulong Power,
    CharacterLook Look,
    float PositionX,
    float PositionY,
    float CurrentHealth,
    float MaxHealth,
    byte SelectedHotbarSlot,
    byte[] InventoryBlob,
    DateTimeOffset UpdatedAtUtc,
    ulong Potential = 0UL,
    float CurrentMana = 80f,
    float MaxMana = 80f,
    float CurrentStamina = 100f,
    float MaxStamina = 100f,
    HeroArchetypeClass Class = HeroArchetypeClass.Vanguard,
    CharacterTraits Flags = CharacterTraits.StarterLoadoutGranted,
    byte[]? ProgressionBlob = null,
    long Gold = 0L,
    long Diamonds = 0L,
    ulong WalletSequence = 0UL,
    int DiamondPity = 0,
    float NeedsFood = -1f,
    float NeedsMalnutrition = 0f,
    float NeedsRest = -1f,
    string StatusEffects = "",
    string WorldId = "skyhaven",
    string ReturnWorldId = "overworld",
    float ReturnPositionX = 0f,
    float ReturnPositionY = 0f,
    bool HasReturnPosition = false,
    long LastOnlineUtcMs = 0L,
    CharacterQuest Quest = default,
    byte[]? Pets = null,
    CharacterShrines Shrines = default,
    CharacterHome Home = default,
    int LifeEndedOnDay = 0)
{
    /// <summary>Gets whether this character's one life is over (ADR-202 D9). No save takes it back.</summary>
    public bool IsLifeEnded => this.LifeEndedOnDay > 0;

    /// <summary>The progression payload; empty for a character that has none, as the column is never null.</summary>
    public byte[] ProgressionBlob { get; init; } = ProgressionBlob ?? [];
}
