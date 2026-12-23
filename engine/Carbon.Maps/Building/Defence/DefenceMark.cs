// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Defence;

/// <summary>
/// The battle state of one guard post tile, kept in the chunk delta so it survives a restart (ADR-096 D7, D8): a running
/// battle, a war horn still owed to its blower, or the cooldown of the plot. It stays when the post is gone.
/// </summary>
/// <param name="OwnerId">Owner of the plot.</param>
/// <param name="CharacterId">Who blew the horn.</param>
/// <param name="IsActive">A battle is running.</param>
/// <param name="IsHornOwed">The battle was cancelled by a restart and the horn is not yet given back.</param>
/// <param name="CooldownUntilTick">World tick the plot may fight again (0 = now).</param>
public readonly record struct DefenceMark(
    ulong OwnerId,
    Guid CharacterId,
    bool IsActive,
    bool IsHornOwed,
    ulong CooldownUntilTick);
