// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Bounties;

/// <summary>
/// The day a character's board stands on (ADR-077 D4): the day their accepted or unclaimed contract was taken, and without
/// one the day of <see cref="Carbon.Maps.Generators.BountyCalendar"/>.
/// </summary>
public static class BountyBoardDay
{
    /// <summary>The day of a board that now shows <paramref name="boardDay"/>.</summary>
    public static int Of(int boardDay, bool holdsContract, int today) => holdsContract ? boardDay : today;
}
