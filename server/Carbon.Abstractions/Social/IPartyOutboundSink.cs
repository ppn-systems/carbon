// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social;

/// <summary>Sends party state (ADR-101) with pooled packets.</summary>
public interface IPartyOutboundSink
{
    /// <summary>Sends a <c>PartyPingShown</c> to each recipient.</summary>
    void SendPartyPing(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind);

    /// <summary>Sends a <c>PartyStatus</c>.</summary>
    void SendPartyStatus(ulong connectionId, PartyStatusView view);

    /// <summary>Sends one member's <c>PartyVitals</c> to the party.</summary>
    void SendPartyVitals(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals);
}
