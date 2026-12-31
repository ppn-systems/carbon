// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Parties.Invitations;

/// <summary>The invitations not answered yet and how long each one stays open (ADR-101 D1). Its caller guards it.</summary>
internal sealed class PartyInvitations(TimeSpan lifetime)
{
    private readonly Dictionary<(Guid Inviter, Guid Invitee), DateTimeOffset> _pending = [];

    public TimeSpan Lifetime { get; } = lifetime;

    /// <summary>Opens an invitation; false while the same one is still open.</summary>
    public bool TryOpen(Guid inviterId, Guid inviteeId, DateTimeOffset now)
    {
        if (_pending.TryGetValue((inviterId, inviteeId), out DateTimeOffset until) && until > now)
        {
            return false;
        }

        // Ignored invites are never answered; drop the expired ones here, off the tick.
        foreach (((Guid, Guid) key, DateTimeOffset expires) in _pending)
        {
            if (expires <= now)
            {
                _ = _pending.Remove(key);
            }
        }

        _pending[(inviterId, inviteeId)] = now + this.Lifetime;
        return true;
    }

    /// <summary>Takes an invitation to answer it; false when there is none or it ran out.</summary>
    public bool TryTake(Guid inviterId, Guid inviteeId, DateTimeOffset now) =>
        _pending.Remove((inviterId, inviteeId), out DateTimeOffset until) && now < until;
}
