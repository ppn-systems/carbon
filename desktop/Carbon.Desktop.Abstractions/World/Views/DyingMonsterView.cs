// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>
/// A monster that was killed and then left the client's Area of Interest. It stays visible for the length of its death
/// instead of vanishing on the frame the server despawns it.
/// </summary>
/// <param name="Entity">Last known render snapshot of the monster, taken just before it was removed.</param>
/// <param name="ElapsedSeconds">Seconds since the monster was recorded as dying.</param>
public readonly record struct DyingMonsterView(RemoteEntityView Entity, float ElapsedSeconds)
{
    /// <summary>Total seconds the death of an ordinary or veteran monster takes.</summary>
    public const float OrdinaryDeathSeconds = 0.9f;

    /// <summary>Total seconds the death of an elite, champion or mythic monster takes.</summary>
    public const float EliteDeathSeconds = 1.2f;

    /// <summary>Total seconds the death of a boss takes.</summary>
    public const float BossDeathSeconds = 2.6f;

    /// <summary>Gets the total seconds the death of a monster of <paramref name="rank"/> takes.</summary>
    /// <param name="rank">The monster's rank.</param>
    public static float DurationFor(MonsterRank rank) => rank switch
    {
        MonsterRank.Boss => BossDeathSeconds,
        MonsterRank.Elite or MonsterRank.Champion or MonsterRank.Mythic => EliteDeathSeconds,
        MonsterRank.Normal or MonsterRank.Veteran or _ => OrdinaryDeathSeconds,
    };
}
