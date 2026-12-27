// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Desktop.Abstractions.World.Duels;

/// <summary>Consensual duels (ADR-084): what the client asks for, and what the server last said.</summary>
public interface IDuelSession
{
    /// <summary>Gets the invitation, countdown or fight under way; null when there is none.</summary>
    DuelView? Current { get; }

    /// <summary>Gets the latest ending or refusal, and when it arrived.</summary>
    (DuelResult Result, ulong OpponentNetworkId, DateTimeOffset At) LastEnd { get; }

    /// <summary>Sends an intent to the server.</summary>
    /// <param name="action">Invite, accept, decline or forfeit.</param>
    /// <param name="targetNetworkId">The other player; 0 for forfeit.</param>
    /// <returns><see langword="true"/> when it was sent.</returns>
    bool TrySend(DuelAction action, ulong targetNetworkId);
}
