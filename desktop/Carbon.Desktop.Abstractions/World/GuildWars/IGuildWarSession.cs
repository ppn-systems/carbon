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

    /// <summary>Challenges the guild with the tag.</summary>
    bool TryChallenge(string targetTag);

    /// <summary>Accepts the challenge.</summary>
    bool TryAccept();

    /// <summary>Declines the challenge, or withdraws the own one.</summary>
    bool TryDecline();

    /// <summary>Signs up to fight.</summary>
    bool TrySignUp();

    /// <summary>Takes the player off the list, or out of the war.</summary>
    bool TryLeave();
}
