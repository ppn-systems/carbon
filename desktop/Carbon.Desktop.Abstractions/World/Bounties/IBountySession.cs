// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Client-side command port for the daily bounty board (ADR-077).
/// </summary>
public interface IBountySession
{
    /// <summary>Requests a fresh bounty board snapshot from the server.</summary>
    bool TryQuery(int tileX = 0, int tileY = 0);

    /// <summary>Accepts the contract in <paramref name="slotIndex"/>.</summary>
    bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0);

    /// <summary>Claims rewards (or delivers items) for the contract in <paramref name="slotIndex"/>.</summary>
    bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0);

    /// <summary>Abandons the active contract in <paramref name="slotIndex"/>.</summary>
    bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0);

    /// <summary>Marks <paramref name="slotIndex"/> as asked about on the board (<see cref="BountyBoardView.PendingAbandonSlot"/>).</summary>
    void AskAbandon(byte? slotIndex);

    /// <summary>Gets the board as the server last described it.</summary>
    BountyBoardView Board { get; }

    /// <summary>Gets the day all boards share, which no command of a world moves, or <see langword="null"/>.</summary>
    int? ClockDay { get; }

    /// <summary>Gets the hour of that day in <c>[0, 24)</c>, or <see langword="null"/>.</summary>
    float? ClockHour { get; }
}
