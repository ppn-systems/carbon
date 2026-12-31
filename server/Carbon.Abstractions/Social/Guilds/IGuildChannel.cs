// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>The Guild chat channel's recipients (ADR-060): chat asks, guilds answer. Thread-safe.</summary>
public interface IGuildChannel
{
    /// <summary>Adds the connections of the sender's online guild members (the sender included).</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="output">Receives the recipients.</param>
    /// <returns><see langword="false"/> when the sender is in no guild.</returns>
    bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output);
}
