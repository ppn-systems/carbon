// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Towers;

namespace Carbon.App.Abstractions.World.Views;

/// <summary>
/// The challenge tower as the server last told it (ADR-225): the player's progress and what chests hold from the latest
/// progress reply, what waits at the keeper, the last floor paid and the run. The client decides none of it.
/// </summary>
public readonly record struct TowerView
{
    /// <summary>Gets the state of the own run.</summary>
    public TowerPhase Phase { get; init; }

    /// <summary>Gets the floor of the run; in a rest, the floor just passed.</summary>
    public ushort Floor { get; init; }

    /// <summary>Gets the monsters still alive on the floor.</summary>
    public byte MonstersLeft { get; init; }

    /// <summary>Gets the seconds left on the floor or the rest.</summary>
    public ushort SecondsLeft { get; init; }

    /// <summary>Gets the seconds the floor or the rest started with.</summary>
    public ushort LimitSeconds { get; init; }

    /// <summary>Gets whether the progress has arrived.</summary>
    public bool HasProgress { get; init; }

    /// <summary>Gets the seconds a floor may take.</summary>
    public ushort FloorSeconds { get; init; }

    /// <summary>Gets the highest floor ever passed.</summary>
    public ushort HighestFloor { get; init; }

    /// <summary>Gets what chests hold and floors pay, by height, lowest first.</summary>
    public ReadOnlyMemory<TowerHeightWire> Heights { get; init; }

    /// <summary>Gets the items the chests of each height may hold, height after height.</summary>
    public ReadOnlyMemory<TowerItemWire> ChestItems { get; init; }

    /// <summary>Gets the gold waiting at the keeper.</summary>
    public int WaitingGold { get; init; }

    /// <summary>Gets the items waiting at the keeper.</summary>
    public ReadOnlyMemory<TowerItemWire> Waiting { get; init; }

    /// <summary>Gets the last floor that paid in this session, or 0.</summary>
    public ushort PaidFloor { get; init; }

    /// <summary>Gets the gold that floor paid.</summary>
    public int PaidGold { get; init; }

    /// <summary>Gets the items that floor paid.</summary>
    public ReadOnlyMemory<TowerItemWire> Paid { get; init; }

    /// <summary>Gets whether part of that pay waits at the keeper.</summary>
    public bool PaidIsHeld { get; init; }

    /// <summary>Gets how many pays have arrived, so a new one can be told from the last.</summary>
    public int PaySerial { get; init; }

    /// <summary>Gets why the latest command was refused.</summary>
    public TowerError Error { get; init; }

    /// <summary>Gets whether a run is going on.</summary>
    public bool IsRunning => this.Phase is TowerPhase.Fighting or TowerPhase.Break;

    /// <summary>Gets whether something waits at the keeper.</summary>
    public bool HasWaiting => this.WaitingGold > 0 || !this.Waiting.IsEmpty;
}
