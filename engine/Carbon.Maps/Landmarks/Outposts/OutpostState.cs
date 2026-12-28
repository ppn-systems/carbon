// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// The one state of a place and its transitions (ADR-205 D4, D5, D8). The server raises and counts; what follows from it
/// is decided here. Time is ticks.
/// </summary>
public sealed class OutpostState
{
    private readonly OutpostTiming _timing;
    private ulong _refillAtTick;
    private bool _hasLosses;

    /// <summary>Initializes a place that is held and whole, or freed.</summary>
    public OutpostState(in OutpostTiming timing, int guards, bool isFreed = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(guards);
        _timing = timing;
        this.Size = guards;
        this.GuardsLeft = guards;
        this.Status = isFreed ? OutpostStatus.Freed : OutpostStatus.Held;
    }

    /// <summary>Gets whether the place is held, leaderless or freed.</summary>
    public OutpostStatus Status { get; private set; }

    /// <summary>Gets whether a garrison stands there now.</summary>
    public bool IsOut { get; private set; }

    /// <summary>Gets the guards of a whole garrison, the leader apart.</summary>
    public int Size { get; }

    /// <summary>Gets the guards a raised garrison has.</summary>
    public int GuardsLeft { get; private set; }

    /// <summary>Gets whether a blow harms the banner (D5).</summary>
    public bool BannerIsOpen => this.Status == OutpostStatus.Leaderless;

    /// <summary>
    /// Says what to do, given how far in tiles the nearest player is. A raised garrison leaves when all are far; one with
    /// losses is made whole only after its time and while no player can see the place.
    /// </summary>
    public OutpostMove Step(ulong tick, float nearestTiles)
    {
        if (this.Status == OutpostStatus.Freed)
        {
            return OutpostMove.None;
        }

        // A garrison killed to the last is not out any more, though the players stay: it may come back out of their view.
        if (this.IsOut && this.GuardsLeft == 0 && this.Status == OutpostStatus.Leaderless)
        {
            this.IsOut = false;
        }

        if (this.IsOut)
        {
            if (nearestTiles <= _timing.LeaveTiles)
            {
                return OutpostMove.None;
            }

            this.IsOut = false;
            return OutpostMove.Withdraw;
        }

        if (_hasLosses && tick >= _refillAtTick && nearestTiles > _timing.ViewTiles)
        {
            _hasLosses = false;
            this.GuardsLeft = this.Size;
            this.Status = OutpostStatus.Held;
        }

        bool anyone = this.GuardsLeft > 0 || this.Status == OutpostStatus.Held;
        if (nearestTiles > _timing.RaiseTiles || !anyone)
        {
            return OutpostMove.None;
        }

        this.IsOut = true;
        return OutpostMove.Raise;
    }

    /// <summary>A guard was killed.</summary>
    public void GuardFell(ulong tick)
    {
        if (this.Status != OutpostStatus.Freed && this.GuardsLeft > 0)
        {
            this.GuardsLeft--;
            this.Lose(tick);
        }
    }

    /// <summary>The leader was killed: the banner is open.</summary>
    public void LeaderFell(ulong tick)
    {
        if (this.Status == OutpostStatus.Held)
        {
            this.Status = OutpostStatus.Leaderless;
            this.Lose(tick);
        }
    }

    /// <summary>The banner was brought down.</summary>
    /// <returns><see langword="false"/> when the banner was not open, and nothing changed.</returns>
    public bool TryFree()
    {
        if (!this.BannerIsOpen)
        {
            return false;
        }

        this.Status = OutpostStatus.Freed;
        this.IsOut = false;
        return true;
    }

    // The time runs from the latest loss, so a place is not refilled in the middle of a long fight.
    private void Lose(ulong tick)
    {
        _hasLosses = true;
        _refillAtTick = tick + _timing.RefillTicks;
    }
}
