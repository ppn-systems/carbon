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
    ulong CooldownUntilTick)
{
    /// <summary>A raid that a war horn has just started.</summary>
    public static DefenceMark Running(ulong ownerId, Guid characterId) => new(ownerId, characterId, true, false, 0UL);

    /// <summary>A raid that has ended: the plot rests until <paramref name="untilTick"/>.</summary>
    public static DefenceMark Cooling(ulong ownerId, Guid characterId, ulong untilTick) => new(ownerId, characterId, false, false, untilTick);

    /// <summary>
    /// What a restart leaves of the mark: a running raid is cancelled and its horn owed, with no cooldown. Any other
    /// mark stays.
    /// </summary>
    public DefenceMark AfterRestart() =>
        this.IsActive ? this with { IsActive = false, IsHornOwed = true, CooldownUntilTick = 0UL } : this;

    /// <summary>The blower has the horn again.</summary>
    public DefenceMark HornReturned() => this with { IsHornOwed = false };

    /// <summary>Gets whether the plot still rests.</summary>
    public bool IsCoolingAt(ulong tick) => this.CooldownUntilTick > tick;
}
