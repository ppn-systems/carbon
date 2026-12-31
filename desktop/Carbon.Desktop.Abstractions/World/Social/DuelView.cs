// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Desktop.Abstractions.World.Social;

/// <summary>
/// The duel as the server last described it (ADR-084). The clocks are the server's durations, counted down from when they
/// arrived, only to show them.
/// </summary>
/// <param name="Phase">Invited, countdown or fighting.</param>
/// <param name="Incoming">Whether the local player is the invited one.</param>
/// <param name="OpponentNetworkId">The other player.</param>
/// <param name="OpponentName">Their character name; empty from the session, filled in for the HUD.</param>
/// <param name="Center">Centre of the ring (countdown and fight).</param>
/// <param name="Radius">Radius of the ring in world units.</param>
/// <param name="ReceivedAt">When the state arrived.</param>
/// <param name="EndsAt">When the invitation, countdown or fight runs out.</param>
/// <param name="ReturnBy">When the local player loses for staying outside the ring; null while inside.</param>
public sealed record DuelView(
    DuelPhase Phase,
    bool Incoming,
    ulong OpponentNetworkId,
    string OpponentName,
    Vector2 Center,
    float Radius,
    DateTimeOffset ReceivedAt,
    DateTimeOffset EndsAt,
    DateTimeOffset? ReturnBy);
