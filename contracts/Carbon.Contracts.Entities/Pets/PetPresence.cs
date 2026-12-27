// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Pets;

/// <summary>Where the chosen pet is (ADR-104 D5, D6).</summary>
public enum PetPresence : byte
{
    /// <summary>No pet is chosen.</summary>
    None = 0,

    /// <summary>It follows its owner.</summary>
    Following = 1,

    /// <summary>It is put away here (duel, war, tower, water, boat) and returns by itself.</summary>
    Hidden = 2,

    /// <summary>It is knocked out and returns by itself.</summary>
    KnockedOut = 3,
}
