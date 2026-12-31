// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Desktop.Abstractions.World.Social;

/// <summary>Consensual duels (ADR-084): what the client asks for, and what the server last said.</summary>
public interface IDuelSession
{
    /// <summary>Gets the invitation, countdown or fight under way; null when there is none.</summary>
    DuelView? Current { get; }

    /// <summary>Gets the latest ending or refusal, and when it arrived.</summary>
    (DuelResult Result, ulong OpponentNetworkId, DateTimeOffset At) LastEnd { get; }

    /// <summary>Challenges a player.</summary>
    bool TryInvite(ulong targetNetworkId);

    /// <summary>Accepts the invitation of a player.</summary>
    bool TryAccept(ulong challengerNetworkId);

    /// <summary>Declines the invitation of a player.</summary>
    bool TryDecline(ulong challengerNetworkId);

    /// <summary>Gives up the duel, or withdraws the own invitation.</summary>
    bool TryForfeit();
}
