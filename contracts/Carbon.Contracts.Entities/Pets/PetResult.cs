// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Pets;

/// <summary>Why a <c>PetsChangedEvent</c> was sent, when something is worth telling the player (ADR-104).</summary>
public enum PetResult : byte
{
    /// <summary>A plain change.</summary>
    None = 0,

    /// <summary>The treat worked and the monster is now a pet.</summary>
    Tamed = 1,

    /// <summary>The monster took the treat and stayed wild.</summary>
    Missed = 2,

    /// <summary>No tameable monster within three tiles; no treat was used.</summary>
    NoTarget = 3,

    /// <summary>The monster is too healthy; no treat was used.</summary>
    TooHealthy = 4,

    /// <summary>Six pets already; no treat was used.</summary>
    StableFull = 5,

    /// <summary>Pets cannot be tamed here or now; no treat was used.</summary>
    NotHere = 6,

    /// <summary>The pet ate.</summary>
    Fed = 7,

    /// <summary>The bag slot holds no food the pet eats, or the pet is full.</summary>
    NotFood = 8,

    /// <summary>The pet was knocked out.</summary>
    KnockedOut = 9,

    /// <summary>The pet is back from being knocked out.</summary>
    Recovered = 10,

    /// <summary>The pet gained a level.</summary>
    LevelUp = 11,

    /// <summary>The pet was released.</summary>
    Released = 12,

    /// <summary>The request names no pet or cannot be done.</summary>
    Refused = 13,

    /// <summary>Someone else fought that beast, or the player has not.</summary>
    NotYours = 14,
}
