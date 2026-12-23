// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Rift;

/// <summary>Root of <c>rift.json</c> (server-only, ADR-106 D8).</summary>
public sealed record RiftDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the clock of one run, in seconds.</summary>
    public int RunSeconds { get; set; }

    /// <summary>Gets or sets how long an offer may be agreed to, in seconds.</summary>
    public int OfferSeconds { get; set; }

    /// <summary>Gets or sets how long a refused pair of rules is kept, in seconds.</summary>
    public int HeldModifierSeconds { get; set; }

    /// <summary>Gets or sets the wait before a fallen member respawns, in seconds.</summary>
    public int RespawnSeconds { get; set; }

    /// <summary>Gets or sets the clock time a death costs, in seconds.</summary>
    public int DeathPenaltySeconds { get; set; }

    /// <summary>Gets or sets how long a disconnected member may stay away, in seconds.</summary>
    public int ReconnectSeconds { get; set; }

    /// <summary>Gets or sets the rewards one character may take in a UTC day.</summary>
    public int DailyRewards { get; set; }

    /// <summary>Gets or sets the clock time that must be left for the bonus, in seconds.</summary>
    public int BonusSecondsLeft { get; set; }

    /// <summary>Gets or sets the bonus, in percent of the reward.</summary>
    public int BonusPercent { get; set; }

    /// <summary>Gets or sets the gold of each tier, tier 1 first.</summary>
    public IReadOnlyList<long> Gold { get; set; } = [];

    /// <summary>Gets or sets the monster bands, five tiers each, lowest first.</summary>
    public IReadOnlyList<RiftBandEntry> Bands { get; set; } = [];
}
