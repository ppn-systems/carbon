// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Abstractions.World;

/// <summary>
/// Result of attempting to enter the authoritative world simulation.
/// </summary>
/// <param name="Status">Outcome status.</param>
/// <param name="PlayerNetworkId">Assigned player entity network ID.</param>
/// <param name="WorldSeed">Deterministic world seed.</param>
/// <param name="GeneratorVersion">World generator version.</param>
/// <param name="TileSize">Tile size in world units.</param>
/// <param name="Frequency">Macro terrain frequency.</param>
/// <param name="PositionX">Spawned world X coordinate.</param>
/// <param name="PositionY">Spawned world Y coordinate.</param>
/// <param name="ServerTick">Current server tick.</param>
/// <param name="TickRate">Configured simulation tick rate.</param>
/// <param name="Look">Saved character look (ADR-042).</param>
/// <param name="SelectedHotbarSlot">Persisted active hotbar slot index.</param>
/// <param name="Power">Current character Power (SM, ADR-080).</param>
/// <param name="Potential">Current spendable Potential (TN, ADR-080).</param>
/// <param name="CurrentHealth">Authoritative health points.</param>
/// <param name="MaxHealth">Derived maximum health points.</param>
/// <param name="CurrentMana">Authoritative mana points.</param>
/// <param name="MaxMana">Derived maximum mana points.</param>
/// <param name="CurrentStamina">Authoritative stamina points.</param>
/// <param name="MaxStamina">Derived maximum stamina points.</param>
/// <param name="Defense">Derived armor defense rating.</param>
/// <param name="ClassId">Persisted hero archetype class identifier.</param>
/// <param name="Traits">Persisted character progression traits bitmask.</param>
/// <param name="UnlockedSkillMask">Unlocked skill bitmask.</param>
/// <param name="ProgressionBlob">Serialized attribute and skill progression payload.</param>
/// <param name="WorldId">Active world zone identifier (ADR-050).</param>
/// <param name="WorldKind">Ruleset classification of the entered world zone (ADR-050).</param>
/// <param name="GeneratorKind">Terrain generator key for the entered world zone (ADR-050).</param>
public readonly record struct EnterWorldOutcome(
    OpStatus Status,
    ulong PlayerNetworkId,
    ulong WorldSeed,
    ushort GeneratorVersion,
    float TileSize,
    float Frequency,
    float PositionX,
    float PositionY,
    ulong ServerTick,
    ushort TickRate,
    CharacterLook Look = default,
    byte SelectedHotbarSlot = 0,
    ulong Power = 100UL,
    ulong Potential = 0UL,
    float CurrentHealth = 100f,
    float MaxHealth = 100f,
    float CurrentMana = 80f,
    float MaxMana = 80f,
    float CurrentStamina = 100f,
    float MaxStamina = 100f,
    float Defense = 2f,
    byte ClassId = 0,
    CharacterTraits Traits = CharacterTraits.StarterLoadoutGranted,
    ulong UnlockedSkillMask = 0UL,
    byte[]? ProgressionBlob = null,
    string WorldId = "skyhaven",
    WorldKind WorldKind = WorldKind.TownHub,
    string GeneratorKind = "skyhaven")
{
    /// <summary>
    /// Gets the other connections that played the character and were taken out of the world for this entry, whatever its
    /// status: each is to be told and closed.
    /// </summary>
    public IReadOnlyList<ulong> EndedConnections { get; init; } = [];

    /// <summary>Gets whose the hero's things are (ADR-204).</summary>
    public ulong OwnerId { get; init; }
}
