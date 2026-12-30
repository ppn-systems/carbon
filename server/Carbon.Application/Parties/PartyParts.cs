// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties.Invitations;
using Carbon.Application.Parties.Membership;
using Carbon.Application.Parties.State;

namespace Carbon.Application.Parties;

/// <summary>Builds the parts of the parties (ADR-101) over one gate and one book of seats.</summary>
public sealed class PartyParts
{
    /// <summary>Initializes a new instance of the <see cref="PartyParts"/> class.</summary>
    /// <param name="rules">Party numbers.</param>
    /// <param name="sink">Outbound party sink.</param>
    /// <param name="notices">The system lines and offers.</param>
    /// <param name="worldOf">Which world a connection is in: a ping reaches the sender's world only.</param>
    /// <param name="blocks">Block lists; <see langword="null"/> blocks nobody.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    public PartyParts(
        PartyRules rules,
        IPartyOutboundSink sink,
        ISystemNoticeService notices,
        Func<ulong, string> worldOf,
        IChatBlockList? blocks = null,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(notices);
        ArgumentNullException.ThrowIfNull(worldOf);
        time ??= TimeProvider.System;

        System.Threading.Lock gate = new();
        PartyOnline online = new();
        PartyBook book = new();
        PartyMessages messages = new(sink, notices);
        PartyMembership membership = new(book, messages);
        PartyInvitations invitations = new(TimeSpan.FromSeconds(rules.InviteLifetimeSeconds));
        PartyJoinRule rule = new(book, blocks);
        PartyInviteAnswering answering = new(gate, online, book, invitations, rule, messages, time);
        PartyInviter inviter = new(online, rule, invitations, answering, messages, notices, time);
        this.Service = new PartyService(gate, online, book, inviter, membership, messages);
        this.Pings = new PartyPings(gate, online, book, sink, blocks, worldOf, time);
        this.Presence = new PartyPresence(gate, online, book, membership, messages, TimeSpan.FromSeconds(rules.SeatHoldSeconds), time);
        this.Roster = new PartyRoster(gate, online, book);
        this.Heartbeat = new PartyHeartbeat(gate, book, membership, sink, time);
    }

    /// <summary>Gets the players' requests.</summary>
    public PartyService Service { get; }

    /// <summary>Gets the players' pings.</summary>
    public PartyPings Pings { get; }

    /// <summary>Gets what keeps the seats through a disconnect.</summary>
    public PartyPresence Presence { get; }

    /// <summary>Gets who is in whose party.</summary>
    public PartyRoster Roster { get; }

    /// <summary>Gets the step of the tick.</summary>
    public PartyHeartbeat Heartbeat { get; }
}
