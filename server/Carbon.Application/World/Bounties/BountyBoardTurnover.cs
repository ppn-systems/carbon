// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Bounties;

namespace Carbon.Application.World.Bounties;

/// <summary>Turns a loaded board to the day it stands on (<see cref="BountyBoardDay"/>).</summary>
internal static class BountyBoardTurnover
{
    /// <summary>Call under the book's gate, with a board that is loaded.</summary>
    public static void MoveLocked(
        BountyProgressBook book, BountyService service, Guid characterId, BountyProgressBook.Character state, int today)
    {
        int day = BountyBoardDay.Of(state.BoardDay, state.HoldsContract, today);
        if (day == state.BoardDay)
        {
            return;
        }

        // A board ahead of today is left from an earlier run, whose day comes round again: leave nothing of it to load.
        if (state.BoardDay > today)
        {
            state.DailyTurnsUsed = 0;
            state.RollStamp = 0;
            state.MetaDirty = true;
        }

        book.StageLocked(characterId, state);
        state.Clear(day);
        state.RollStamp = service.StampFor(day);
        service.FillCharacterContracts(characterId, day, 1, state.RollStamp, state.Templates);
    }
}
