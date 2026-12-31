// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>The end of a character's one life (ADR-202 D10).</summary>
/// <param name="CharacterId">Whose life ended.</param>
/// <param name="AccountId">Whose character it is.</param>
/// <param name="Day">The day of the world it ended on, from 1.</param>
/// <param name="Power">The sức mạnh the character had then.</param>
public readonly record struct LifeEnd(Guid CharacterId, Guid AccountId, int Day, ulong Power);
