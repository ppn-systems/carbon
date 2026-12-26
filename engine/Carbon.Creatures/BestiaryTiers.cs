// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures;

/// <summary>
/// What a character knows of a monster from the kills of it (ADR-079): the first kill names it, more kills open its
/// values and then its drops. One kill of a boss opens everything. The creative view is not knowledge and is not asked
/// here.
/// </summary>
public static class BestiaryTiers
{
    /// <summary>Kills that open the values of a monster.</summary>
    public const int ValuesKills = 5;

    /// <summary>Kills that open the drops of a monster.</summary>
    public const int DropsKills = 10;

    /// <summary>Kills that open everything a boss has to tell.</summary>
    public const int BossKills = 1;

    /// <summary>Gets whether the values are open after <paramref name="kills"/>.</summary>
    public static bool KnowsValues(uint kills, bool isBoss) => kills >= ValuesKills || (isBoss && kills >= BossKills);

    /// <summary>Gets whether the drops are open after <paramref name="kills"/>.</summary>
    public static bool KnowsDrops(uint kills, bool isBoss) => kills >= DropsKills || (isBoss && kills >= BossKills);

    /// <summary>
    /// Gets whether the kill that made <paramref name="kills"/> is one that announces the drops: the one that opens them,
    /// and for a boss also the kill that reaches <see cref="DropsKills"/>.
    /// </summary>
    public static bool AnnouncesDrops(uint kills, bool isBoss) => kills == DropsKills || (isBoss && kills == BossKills);
}
