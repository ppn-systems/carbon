// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// The moment of a contract handed in: from the answer that took it, the creature stays under a seal before the next offer
/// hangs there. It starts only on what the server said.
/// </summary>
internal sealed class BountyHandIn
{
    public const float Seconds = 1.2f;

    private IReadOnlyList<BountyContractView>? _before;
    private BountyContractView? _asked;
    private int _day;

    /// <summary>Gets the contract shown under its seal, or <see langword="null"/> outside the moment.</summary>
    public BountyContractView? Shown { get; private set; }

    /// <summary>Gets when the moment started.</summary>
    public float Since { get; private set; }

    /// <summary>Takes that this window asked to hand in <paramref name="contract"/> of <paramref name="board"/>.</summary>
    public void Asked(BountyContractView contract, in BountyBoardView board)
    {
        _asked = contract;
        _before = board.Contracts;
        _day = board.DayNumber;
    }

    /// <summary>Drops what was asked: the contract was given up instead.</summary>
    public void Forget() => _asked = null;

    /// <summary>Starts the moment on the answer and ends it in time, once per frame.</summary>
    public void Follow(in BountyBoardView board, float time)
    {
        if (this.Shown is not null && !(time - this.Since < Seconds))
        {
            this.End();
        }

        // The same contracts mean that no answer has come yet.
        if (_asked is not { } asked || ReferenceEquals(board.Contracts, _before))
        {
            return;
        }

        _asked = null;
        if (board.DayNumber == _day && board.Refusal == BountyRefusal.None && asked.SlotIndex < board.Contracts.Count &&
            board.Contracts[asked.SlotIndex].State == BountySlotState.Available)
        {
            this.Shown = asked;
            this.Since = time;
        }
    }

    public void End() => this.Shown = null;

    public void Reset()
    {
        _asked = null;
        this.End();
    }
}
