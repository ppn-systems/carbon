// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Desktop.Abstractions.World.GuildWars;

/// <summary>Scheduled guild wars (ADR-097): what the client asks for, and what the server last said.</summary>
public interface IGuildWarSession
{
    /// <summary>Gets the war the local player's guild is in; null when there is none.</summary>
    GuildWarView? Current { get; }

    /// <summary>Gets the latest ending or refusal, and when it arrived.</summary>
    (GuildWarResult Result, string OpponentName, int Renown, DateTimeOffset At) LastNotice { get; }

    /// <summary>Sends an intent to the server.</summary>
    /// <param name="action">Challenge, accept, decline, sign up or leave.</param>
    /// <param name="targetTag">The other guild's tag (challenge only).</param>
    /// <returns><see langword="true"/> when it was sent.</returns>
    bool TrySend(GuildWarAction action, string targetTag);
}
