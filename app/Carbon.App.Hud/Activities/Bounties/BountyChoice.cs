// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.App.Hud.Activities.Bounties;

/// <summary>Which poster is chosen: the one pressed since the board opened, else the contract taken, else the last chosen, else the first.</summary>
internal sealed class BountyChoice
{
    private int? _picked;
    private int _last;

    public void Pick(int slot)
    {
        _picked = slot;
        _last = slot;
    }

    /// <summary>Takes that the board was opened again.</summary>
    public void Reopen() => _picked = null;

    /// <summary>The chosen slot on a board, within its contracts.</summary>
    public int On(in BountyBoardView board)
    {
        int count = board.Contracts.Count;
        if (_picked is int picked && picked < count)
        {
            return picked;
        }

        for (int i = 0; i < count; i++)
        {
            if (board.Contracts[i].State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                return i;
            }
        }

        return _last < count ? _last : 0;
    }
}
