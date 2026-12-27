// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Rift;

/// <summary>Fixed rules of rifts (ADR-106, ADR-189), shared by the server, the client and the balance simulation.</summary>
public static class RiftRules
{
    /// <summary>Highest tier.</summary>
    public const int MaxTier = 20;

    /// <summary>Fewest members of a run (ADR-189 D1).</summary>
    public const int MinMembers = 1;

    /// <summary>Fewest who must agree where two or more were asked: a leader is never sent in alone (ADR-189 D3).</summary>
    public const int PartyAgreed = 2;

    /// <summary>Most members of a run.</summary>
    public const int MaxMembers = 4;

    /// <summary>Monster rooms before the boss room.</summary>
    public const int MonsterRooms = 3;

    /// <summary>Rooms of one run, the boss room last.</summary>
    public const int Rooms = MonsterRooms + 1;

    /// <summary>Minutes on the clock of a run, as the client shows them; <c>rift.json</c>'s <c>runSeconds</c> agrees.</summary>
    public const int ClockMinutes = 15;

    /// <summary>How long the members stay in a cleared room, so that its last monster is seen to die.</summary>
    public const int LastBlowSeconds = 2;

    /// <summary>Between the move into the next room and its monsters.</summary>
    public const int BreakSeconds = 3;

    /// <summary>How long the members stay after the boss before they go home.</summary>
    public const int FarewellSeconds = 4;

    /// <summary>Monster level of tier 1.</summary>
    public const int FirstLevel = 10;

    /// <summary>Monster level of the last tier.</summary>
    public const int LastLevel = 100;

    /// <summary>
    /// Monster health of a run for one, as a share of the base (ADR-189 D5): 1.6 for two, halved, so that one person
    /// needs about as long as each of two.
    /// </summary>
    public const float SoloHealth = 0.8f;

    /// <summary>
    /// Monster damage of a run for one, as a share of the base (ADR-189 D5): the blows of a whole room fall on one
    /// person, and set by the balance simulation so that one clears every tier within the clock.
    /// </summary>
    public const float SoloDamage = 0.55f;

    /// <summary>Extra monster health for each member above one, as a share of the base.</summary>
    public const float HealthPerExtraMember = 0.6f;

    /// <summary>Volatile: share of a victim's maximum health an explosion takes.</summary>
    public const float ExplosionShare = 0.12f;

    /// <summary>Volatile: reach of an explosion, in tiles.</summary>
    public const float ExplosionTiles = 2f;

    /// <summary>Bodyguards: elite guards beside the boss.</summary>
    public const int Bodyguards = 2;

    /// <summary>Toxic floor: share of maximum health a pool takes each second.</summary>
    public const float PoolShare = 0.03f;

    /// <summary>Swift: monster speed multiplier.</summary>
    public const float SwiftSpeed = 1.3f;

    /// <summary>Withering: share of every heal that still lands.</summary>
    public const float WitheredHealing = 0.5f;

    /// <summary>Frenzied: monster damage multiplier.</summary>
    public const float FrenziedDamage = 1.25f;

    /// <summary>Fortified: monster health multiplier.</summary>
    public const float FortifiedHealth = 1.3f;

    /// <summary>Regenerating: share of maximum health a monster regains each second.</summary>
    public const float RegenShare = 0.005f;

    /// <summary>Regenerating: the boss's share, smaller because its health is far larger.</summary>
    public const float BossRegenShare = 0.002f;

    /// <summary>Vampiric: share of the damage dealt that heals the monster.</summary>
    public const float VampiricShare = 1f;

    /// <summary>Swarming: monster count multiplier, rounded up.</summary>
    public const float SwarmingCount = 1.4f;

    /// <summary>Item code of the material a rift pays (ADR-120).</summary>
    public const string ShardItem = "rift_shard";

    /// <summary>Item code of the scroll some first clears pay.</summary>
    public const string ScrollItem = "enchant_scroll_ancient";

    /// <summary>Shards added by the first clear of a tier.</summary>
    public const int FirstClearShards = 3;

    /// <summary>Every tier that is a multiple of this pays a scroll on its first clear.</summary>
    public const int ScrollEveryTiers = 5;

    /// <summary>Gets the shards of a paid clear.</summary>
    public static int ShardsFor(int tier) => 1 + (tier / 5);

    /// <summary>Gets the scrolls of the first clear of a tier.</summary>
    public static int FirstClearScrolls(int tier) => tier % ScrollEveryTiers == 0 ? 1 : 0;

    /// <summary>Gets the monster level of a tier, rising evenly from the first to the last.</summary>
    public static int LevelOf(int tier)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tier, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tier, MaxTier);
        return FirstLevel + (int)MathF.Round((tier - 1) * (LastLevel - FirstLevel) / (float)(MaxTier - 1));
    }

    /// <summary>Gets the highest tier a player who has cleared <paramref name="best"/> may enter.</summary>
    public static int OpenTierFor(int best) => Math.Clamp(best + 1, 1, MaxTier);

    /// <summary>Gets whether a tier is open to a player who has cleared <paramref name="best"/>.</summary>
    public static bool IsOpenTo(int tier, int best) => tier <= OpenTierFor(best);

    /// <summary>Gets the monster health multiplier for a run of <paramref name="members"/>.</summary>
    public static float HealthFor(int members) => members <= 1 ? SoloHealth : 1f + (HealthPerExtraMember * (members - 1));

    /// <summary>Gets the monster damage multiplier for a run of <paramref name="members"/>.</summary>
    public static float DamageFor(int members) => members <= 1 ? SoloDamage : 1f;

    /// <summary>Gets how many of those asked must agree and set out: one who was asked alone, else at least two.</summary>
    public static int AgreedNeeded(int asked) => Math.Min(asked, PartyAgreed);

    /// <summary>Gets the UTC day of <paramref name="now"/>, on which the daily reward limit resets.</summary>
    public static int DayOf(DateTimeOffset now) => (int)(now.ToUnixTimeSeconds() / 86_400L);
}
