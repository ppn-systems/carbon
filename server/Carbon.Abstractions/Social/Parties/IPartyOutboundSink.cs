// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social.Parties;

/// <summary>Sends party state (ADR-101) with pooled packets.</summary>
public interface IPartyOutboundSink
{
    /// <summary>Sends a <c>PartyPingedEvent</c> to each recipient.</summary>
    void SendPartyPingedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind);

    /// <summary>Sends a <c>PartyChangedEvent</c>.</summary>
    void SendPartyChangedEvent(ulong connectionId, PartyStatusView view);

    /// <summary>Sends one member's <c>PartyVitalsChangedEvent</c> to the party.</summary>
    void SendPartyVitalsChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals);
}
