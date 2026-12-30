// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>What <see cref="PlateRule"/> asks about one actor.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Rank">A monster's rank.</param>
/// <param name="DistanceSq">Squared world distance to the hero.</param>
/// <param name="IsTarget">Whether it is locked or under the pointer.</param>
/// <param name="IsHurt">Whether it has lost health.</param>
/// <param name="AttackedLately">Whether it attacked a moment ago.</param>
/// <param name="IsGoal">Whether it is the villager the accepted quest goes to.</param>
/// <param name="IsSmithInReach">Whether it is a smith whose forge the hero can open from here.</param>
internal readonly record struct PlateSubject(
    EntityKind Kind, MonsterRank Rank, float DistanceSq, bool IsTarget, bool IsHurt, bool AttackedLately, bool IsGoal = false, bool IsSmithInReach = false);
