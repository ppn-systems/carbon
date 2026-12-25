// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Maps.Generators;

namespace Carbon.Application.Bounties;

/// <summary>
/// The day a character's board stands on (ADR-077 D4): the day their accepted or unclaimed contract was taken, and without
/// one the server's day. No command of a world moves that day.
/// </summary>
public static class BountyBoardDay
{
    /// <summary>The server's day: the worlds tick together, and a world's clock offset (<c>/time</c>) is left out.</summary>
    public static int Today(ulong serverTick, ushort tickRate) => WorldProgression.ComputeDayNumber(serverTick, 0L, tickRate);

    /// <summary>Whether a contract in <paramref name="state"/> keeps its board.</summary>
    public static bool Holds(BountySlotState state) => state is BountySlotState.Accepted or BountySlotState.Completed;

    /// <summary>The day of a board that now shows <paramref name="boardDay"/>.</summary>
    public static int Of(int boardDay, bool holdsContract, int today) => holdsContract ? boardDay : today;
}
