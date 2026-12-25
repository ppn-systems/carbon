// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Bounties;

/// <summary>
/// The rows a board keeps about itself beside its slots (ADR-077 D4), under slot numbers no contract slot has. Each holds
/// one number in the row's progress.
/// </summary>
public static class BountyBoardRows
{
    /// <summary>The target of the contract that holds the board: a changed monster pool must not swap it.</summary>
    public const byte HeldTarget = 252;

    /// <summary>The required count of that contract.</summary>
    public const byte HeldCount = 253;

    /// <summary>The stamp the board was rolled with.</summary>
    public const byte RollStamp = 254;

    /// <summary>The daily turns consumed on the board's day.</summary>
    public const byte TurnsUsed = 255;
}
