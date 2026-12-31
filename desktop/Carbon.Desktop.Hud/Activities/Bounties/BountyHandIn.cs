// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.ItemCells;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// The moment of a contract handed in: from the answer that took it, the creature stays under a seal before the next offer
/// hangs there. It starts only on what the server said.
/// </summary>
internal sealed class BountyHandIn
{
    private readonly HandInMoment _moment = new();
    private IReadOnlyList<BountyContractView>? _before;
    private BountyContractView _asked = default!;
    private BountyContractView _shown = default!;
    private int _day;

    /// <summary>Gets the contract shown under its seal, or <see langword="null"/> outside the moment.</summary>
    public BountyContractView? Shown => _moment.Running ? _shown : null;

    /// <summary>Gets when the moment started.</summary>
    public float Since => _moment.Since;

    /// <summary>Takes that this window asked to hand in <paramref name="contract"/> of <paramref name="board"/>.</summary>
    public void Asked(BountyContractView contract, in BountyBoardView board)
    {
        _asked = contract;
        _before = board.Contracts;
        _day = board.DayNumber;
        _moment.Ask();
    }

    /// <summary>Drops what was asked: the contract was given up instead.</summary>
    public void Forget() => _moment.Forget();

    /// <summary>Starts the moment on the answer and ends it in time, once per frame.</summary>
    public void Follow(in BountyBoardView board, float time)
    {
        _moment.Follow(time);

        // The same contracts mean that no answer has come yet.
        if (!_moment.Asking || ReferenceEquals(board.Contracts, _before))
        {
            return;
        }

        bool took = board.DayNumber == _day && board.Refusal == BountyRefusal.None && _asked.SlotIndex < board.Contracts.Count &&
            board.Contracts[_asked.SlotIndex].State == BountySlotState.Available;
        if (took)
        {
            _shown = _asked;
        }

        _moment.Answer(took, time);
    }

    public void End() => _moment.End();

    public void Reset() => _moment.Reset();
}
