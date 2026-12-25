// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Chat;

/// <summary>The last chat lines of each player, kept in memory for <c>/report</c>. Thread-safe.</summary>
public interface IChatEvidence
{
    /// <summary>
    /// Finds a player who is online or left less than ten minutes ago, with the lines that count as evidence for
    /// <paramref name="reporterCharacterId"/>: every channel line, and only the whispers that reporter received.
    /// </summary>
    /// <param name="name">The character name, in any case.</param>
    /// <param name="reporterCharacterId">Who is reporting.</param>
    /// <param name="subject">The player found.</param>
    /// <returns>Whether such a player is known.</returns>
    bool TryGetReportSubject(string name, Guid reporterCharacterId, out ReportSubject subject);
}
