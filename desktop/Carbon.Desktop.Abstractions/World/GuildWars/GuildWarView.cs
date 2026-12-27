// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Desktop.Abstractions.World.GuildWars;

/// <summary>
/// The guild war as the server last described it (ADR-097). The clocks are the server's durations, counted from when they
/// arrived, only to show them.
/// </summary>
/// <param name="Phase">Where the war stands.</param>
/// <param name="Result">How it ended (ended only).</param>
/// <param name="OpponentName">The other guild.</param>
/// <param name="OpponentTag">The other guild's tag, shown over its members.</param>
/// <param name="Incoming">Whether the local guild was the one challenged.</param>
/// <param name="SignedUp">Whether the local player is on the list or on the field.</param>
/// <param name="Arena">Which battlefield.</param>
/// <param name="OwnCount">Fighters of the local guild.</param>
/// <param name="EnemyCount">Fighters of the other guild.</param>
/// <param name="OwnScore">The local guild's score.</param>
/// <param name="EnemyScore">The other guild's score.</param>
/// <param name="CentreFlag">Holder of the middle flag.</param>
/// <param name="NorthFlag">Holder of the north flag.</param>
/// <param name="SouthFlag">Holder of the south flag.</param>
/// <param name="Renown">Renown won (ended only).</param>
/// <param name="EndsAt">When the phase runs out.</param>
/// <param name="RespawnAt">When the local player stands up; null while standing.</param>
/// <param name="ExpiresAt">When the view is stale: the server repeats it once a second.</param>
public sealed record GuildWarView(
    GuildWarPhase Phase,
    GuildWarResult Result,
    string OpponentName,
    string OpponentTag,
    bool Incoming,
    bool SignedUp,
    int Arena,
    int OwnCount,
    int EnemyCount,
    int OwnScore,
    int EnemyScore,
    GuildWarFlagOwner CentreFlag,
    GuildWarFlagOwner NorthFlag,
    GuildWarFlagOwner SouthFlag,
    int Renown,
    DateTimeOffset EndsAt,
    DateTimeOffset? RespawnAt,
    DateTimeOffset ExpiresAt)
{
    /// <summary>Gets whether the local player is on the battlefield.</summary>
    public bool OnField => this.SignedUp && this.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting;
}
