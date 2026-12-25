// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Bounties;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Bounties;

/// <summary>Puts the stored rows of one board day back on a character's board.</summary>
internal static class BountyBoardReader
{
    /// <summary>Call under the book's gate. Without rows the board is a new one of <paramref name="today"/>.</summary>
    public static void ReadLocked(
        BountyService service,
        Guid characterId,
        BountyProgressBook.Character state,
        IReadOnlyList<BountyProgressRecord> rows,
        int today)
    {
        state.Clear(rows.Count > 0 ? rows[0].DayNumber : today);
        state.RollStamp = 0;

        // Slot rows and the turn counter row are written one at a time, the counter last: a stop between them leaves
        // turns that only the slot rows show.
        byte turnsInSlots = 0;
        bool hasTurnsRow = false;
        ushort heldTarget = 0;
        ushort heldCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            BountyProgressRecord row = rows[i];
            if (row.SlotIndex == BountyBoardRows.TurnsUsed)
            {
                state.DailyTurnsUsed = (byte)Math.Min(byte.MaxValue, (int)row.Progress);
                hasTurnsRow = true;
            }
            else if (row.SlotIndex == BountyBoardRows.RollStamp)
            {
                state.RollStamp = row.Progress;
            }
            else if (row.SlotIndex == BountyBoardRows.HeldTarget)
            {
                heldTarget = row.Progress;
            }
            else if (row.SlotIndex == BountyBoardRows.HeldCount)
            {
                heldCount = row.Progress;
            }
            else if (row.SlotIndex < BountyService.DailySlotCount)
            {
                BountySlotState slot = row.State == BountySlotState.Claimed ? BountySlotState.Available : row.State;
                if (row.State != BountySlotState.Available)
                {
                    turnsInSlots++;
                }

                state.Slots[row.SlotIndex] = new BountyProgressBook.SlotState
                {
                    State = slot,
                    Progress = slot == BountySlotState.Available ? (ushort)0 : row.Progress,
                };
                if (slot == BountySlotState.Accepted)
                {
                    state.AcceptedSlotMask |= (byte)(1 << row.SlotIndex);
                }
            }
        }

        if (!hasTurnsRow && turnsInSlots > state.DailyTurnsUsed)
        {
            state.DailyTurnsUsed = turnsInSlots;
        }

        if (state.RollStamp == 0)
        {
            state.RollStamp = service.StampFor(state.BoardDay);
        }

        service.FillCharacterContracts(
            characterId, state.BoardDay, Math.Max(1, (int)state.DailyTurnsUsed), state.RollStamp, state.Templates);

        for (int i = 0; heldTarget != 0 && heldCount != 0 && i < BountyService.DailySlotCount; i++)
        {
            if (BountyProgressRecord.Holds(state.Slots[i].State))
            {
                state.Templates[i] = service.AsAccepted(i, state.Templates[i], heldTarget, heldCount);
            }
        }
    }
}
