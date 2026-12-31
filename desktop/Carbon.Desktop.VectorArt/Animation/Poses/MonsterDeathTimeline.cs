// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// The moments of one death, in seconds since it started: white until <see cref="FlashSeconds"/>, staggering until
/// <see cref="StaggerEndSeconds"/>, falling until <see cref="LandSeconds"/>, springing up until
/// <see cref="BounceEndSeconds"/>, lying until <see cref="FadeSeconds"/> and gone at <see cref="EndSeconds"/>.
/// </summary>
/// <param name="FlashSeconds">End of the white flash.</param>
/// <param name="StaggerEndSeconds">Start of the fall; after the flash only for a boss, which staggers until then.</param>
/// <param name="LandSeconds">When the body meets the ground.</param>
/// <param name="BounceEndSeconds">End of the spring after landing.</param>
/// <param name="FadeSeconds">When the body starts to leave.</param>
/// <param name="EndSeconds">When nothing is left.</param>
/// <param name="Breaks">Whether the body gives off squares as it goes.</param>
/// <param name="IsBoss">Whether this is a boss's death: it trembles, bursts and keeps its light while it lies.</param>
public readonly record struct MonsterDeathTimeline(
    float FlashSeconds,
    float StaggerEndSeconds,
    float LandSeconds,
    float BounceEndSeconds,
    float FadeSeconds,
    float EndSeconds,
    bool Breaks,
    bool IsBoss)
{
    /// <summary>Times a boss bursts while it staggers.</summary>
    public const int BossBursts = 3;

    /// <summary>Gets when a staggering boss bursts.</summary>
    /// <param name="index">Which burst, from 0 to <see cref="BossBursts"/> exclusive.</param>
    public static float BossBurstSeconds(int index) => 0.2f + (0.22f * index);

    /// <summary>Gets the moments of the death of a monster of <paramref name="rank"/>.</summary>
    /// <param name="rank">The monster's rank.</param>
    /// <param name="low">Whether the Low graphics quality asks for the short death without squares.</param>
    public static MonsterDeathTimeline For(MonsterRank rank, bool low)
    {
        float length = DyingMonsterView.DurationFor(rank);
        if (rank == MonsterRank.Boss)
        {
            return low
                ? new MonsterDeathTimeline(0.12f, 0.5f, 0.75f, 0.75f, 1.1f, 1.4f, false, true)
                : new MonsterDeathTimeline(0.12f, 0.9f, 1.25f, 1.35f, 2f, length, true, true);
        }

        if (low)
        {
            return new MonsterDeathTimeline(0.05f, 0.05f, 0.25f, 0.25f, 0.4f, 0.55f, false, false);
        }

        float stretch = length / DyingMonsterView.OrdinaryDeathSeconds;
        return new MonsterDeathTimeline(0.05f * stretch, 0.05f * stretch, 0.23f * stretch, 0.33f * stretch, 0.7f * stretch, length, true, false);
    }
}
