// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Forge;

/// <summary>
/// Why a series of paid attempts ended (ADR-197). The server decides it; the client only says it.
/// Wire values are stable: append new members, never renumber.
/// </summary>
public enum SeriesStop : byte
{
    /// <summary>The series has not ended.</summary>
    None = 0,

    /// <summary>Every attempt asked for was made.</summary>
    CountUsed = 1,

    /// <summary>What the series was after was reached.</summary>
    Reached = 2,

    /// <summary>The thing worked on broke.</summary>
    Broken = 3,

    /// <summary>The purse cannot pay the next attempt.</summary>
    ShortOfGold = 4,

    /// <summary>The bag lacks a material of the next attempt.</summary>
    ShortOfMaterial = 5,

    /// <summary>The picked protection would be needed by the next attempt and none is left.</summary>
    ShortOfProtection = 6,
}
