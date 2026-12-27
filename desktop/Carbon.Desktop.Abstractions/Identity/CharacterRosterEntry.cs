// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Character summary entry displayed on the online character selection screen.
/// </summary>
/// <param name="CharacterId">Unique persistent character identifier.</param>
/// <param name="Name">Display character name.</param>
/// <param name="Power">Current character Power (SM, ADR-080).</param>
/// <param name="ZoneTier">Danger/progression tier at the saved world position.</param>
/// <param name="PositionX">Saved world X position.</param>
/// <param name="PositionY">Saved world Y position.</param>
/// <param name="Look">Saved look: race, body type and option choices (ADR-042).</param>
/// <param name="Class">Persisted hero archetype class.</param>
/// <param name="Traits">Persisted character progression traits bitmask.</param>
public sealed record CharacterRosterEntry(
    Guid CharacterId,
    string Name,
    ulong Power,
    byte ZoneTier,
    float PositionX,
    float PositionY,
    CharacterLook Look = default,
    HeroArchetypeClass Class = HeroArchetypeClass.Vanguard,
    CharacterTraits Traits = CharacterTraits.None);
