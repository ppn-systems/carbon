// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Identity;

/// <summary>Why a signed-in account may or may not play in a local world (ADR-203 D2, D7).</summary>
public enum SeatOutcome
{
    /// <summary>The account may play.</summary>
    Seated = 0,

    /// <summary>The world is not open to others.</summary>
    Closed = 1,

    /// <summary>The world holds as many players as it takes.</summary>
    Full = 2,

    /// <summary>The owner sent the account out; it stays out until the world is opened anew.</summary>
    SentOut = 3,
}
