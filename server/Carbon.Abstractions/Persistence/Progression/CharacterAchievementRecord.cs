// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>Saved achievement progress of a character (<c>character_achievements</c>, ADR-108 D7).</summary>
/// <param name="CharacterId">Character identifier.</param>
/// <param name="Counters">Progress as <c>name=value</c> pairs joined by <c>;</c>.</param>
/// <param name="Earned">Earned achievement ids joined by <c>;</c>.</param>
/// <param name="TitleId">The shown title; empty when none.</param>
public sealed record CharacterAchievementRecord(Guid CharacterId, string Counters, string Earned, string TitleId);
