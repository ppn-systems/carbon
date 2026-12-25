// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

using Carbon.Contracts.Social;

namespace Carbon.Combat.War;

/// <summary>The numbers and pure decisions of a guild war (ADR-097).</summary>
public static class GuildWarRules
{
    /// <summary>Fewest fighters a side needs.</summary>
    public const int MinPerSide = 3;

    /// <summary>Most fighters a side may field.</summary>
    public const int MaxPerSide = 10;

    /// <summary>Seconds the challenged guild has to answer.</summary>
    public const int ChallengeSeconds = OfferLifetimes.GuildWarSeconds;

    /// <summary>Seconds both guilds have to sign fighters up.</summary>
    public const int SignUpSeconds = OfferLifetimes.GuildWarSeconds;

    /// <summary>Seconds the fighters wait in their camps before the fight.</summary>
    public const int DeploySeconds = 10;

    /// <summary>Longest fight in seconds.</summary>
    public const int FightSeconds = 900;

    /// <summary>Seconds the result is shown before the fighters are sent home.</summary>
    public const int ResultSeconds = 8;

    /// <summary>Score that wins at once.</summary>
    public const int TargetScore = 600;

    /// <summary>Seconds between flag points.</summary>
    public const int FlagPointSeconds = 5;

    /// <summary>Seconds a side must stand alone on a flag to take it.</summary>
    public const int CaptureSeconds = 5;

    /// <summary>Radius around a flag that counts as standing on it, in tiles.</summary>
    public const float FlagRadiusTiles = 3f;

    /// <summary>Points for bringing an enemy down.</summary>
    public const int DownPoints = 5;

    /// <summary>Seconds a side may have nobody on the field before the side that is there wins.</summary>
    public const int ForfeitSeconds = 30;

    /// <summary>Seconds before two guilds may challenge each other again after a challenge that came to nothing.</summary>
    public const int ChallengeCooldownSeconds = 600;

    /// <summary>Seconds a downed fighter waits before standing up in the camp.</summary>
    public const int RespawnSeconds = 10;

    /// <summary>Hours a member must have been in the guild to sign up.</summary>
    public const int JoinWaitHours = 24;

    /// <summary>Renown for winning.</summary>
    public const int WinRenown = 20;

    /// <summary>Renown for losing, and for each side of a tie.</summary>
    public const int LossRenown = 5;

    /// <summary>Wars a guild can earn renown from per UTC day.</summary>
    public const int ScoredWarsPerDay = 3;

    /// <summary>Seconds between two attempts to send a fighter home.</summary>
    public const int ReturnRetrySeconds = 5;

    /// <summary>Seconds an ended war still waits for a fighter who is on the way.</summary>
    public const int ArrivalWaitSeconds = 60;

    /// <summary>Gets whether a rank speaks for its guild: declares, answers and is offered the answer.</summary>
    public static bool MayLead(GuildRank rank) => rank is GuildRank.Leader or GuildRank.Officer;

    /// <summary>Gets the first of <paramref name="arenas"/> arenas that no war has taken, or -1.</summary>
    /// <param name="taken">Bit per taken arena.</param>
    /// <param name="arenas">How many arenas there are.</param>
    public static int FreeArena(ulong taken, int arenas)
    {
        for (int arena = 0; arena < arenas; arena++)
        {
            if ((taken & (1UL << arena)) == 0UL)
            {
                return arena;
            }
        }

        return -1;
    }

    /// <summary>Gets whether a member who joined at <paramref name="joinedUnixSeconds"/> may fight.</summary>
    public static bool HasWaited(long joinedUnixSeconds, long nowUnixSeconds) =>
        nowUnixSeconds - joinedUnixSeconds >= JoinWaitHours * 3600L;

    /// <summary>
    /// Gets how many of each side's sign-ups fight: at most ten, and the larger side at most one more than the smaller.
    /// Returns (0, 0) when a side has fewer than three.
    /// </summary>
    public static (int First, int Second) FieldedSizes(int first, int second)
    {
        first = Math.Min(first, MaxPerSide);
        second = Math.Min(second, MaxPerSide);
        return first < MinPerSide || second < MinPerSide
            ? (0, 0)
            : (Math.Min(first, second + 1), Math.Min(second, first + 1));
    }

    /// <summary>Gets the renown one guild earns.</summary>
    /// <param name="ownScore">The guild's score.</param>
    /// <param name="enemyScore">The other guild's score.</param>
    /// <param name="scoredToday">Wars that already gave the guild renown this UTC day.</param>
    /// <param name="metToday">Whether the two guilds already had a war that counted this UTC day.</param>
    public static int Renown(int ownScore, int enemyScore, int scoredToday, bool metToday) =>
        metToday || scoredToday >= ScoredWarsPerDay ? 0 : ownScore > enemyScore ? WinRenown : LossRenown;
}
