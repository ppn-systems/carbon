// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Social.Parties;

/// <summary>The Party chat channel's recipients (ADR-101): chat asks, parties answer. Thread-safe.</summary>
public interface IPartyChannel
{
    /// <summary>Adds the online members of the sender's party to <paramref name="output"/>; false when in no party.</summary>
    bool TryCollectPartyRecipients(ulong connectionId, List<ulong> output);
}
