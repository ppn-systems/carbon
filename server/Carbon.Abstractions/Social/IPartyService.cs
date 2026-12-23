// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Social;

/// <summary>Party requests and the party chat channel's recipients (ADR-101).</summary>
public interface IPartyService
{
    /// <summary>Applies a request; a refusal answers with a system notice.</summary>
    void Command(ulong connectionId, PartyAction action, string? targetName);

    /// <summary>Adds the online members of the sender's party to <paramref name="output"/>; false when in no party.</summary>
    bool TryCollectPartyRecipients(ulong connectionId, List<ulong> output);
}
