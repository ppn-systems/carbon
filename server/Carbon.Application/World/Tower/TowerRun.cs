// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Items.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>One run in one arena. Never stored: a restart ends it (ADR-095 D8). Touched only under the tower world's lock.</summary>
internal sealed class TowerRun(Guid characterId, int arena, int floor)
{
    public Guid CharacterId { get; } = characterId;

    public int Arena { get; } = arena;

    public int Floor { get; set; } = floor;

    /// <summary><see cref="TowerPhase.None"/> while the climber is still on the way to the arena.</summary>
    public TowerPhase Phase { get; set; }

    /// <summary>The top is cleared and recorded; the climber stays a moment and nothing can go wrong any more.</summary>
    public bool IsFarewell => this.Phase == TowerPhase.Break && this.Floor >= TowerRules.FloorCount;

    /// <summary>The climber leaves: after the top that completes the run.</summary>
    public TowerEndReason LeaveReason => this.IsFarewell ? TowerEndReason.Completed : TowerEndReason.Left;

    /// <summary>The climber's connection, or 0 while disconnected.</summary>
    public ulong ConnectionId { get; set; }

    /// <summary>Tick the floor timer runs out, or the rest ends.</summary>
    public ulong DeadlineTick { get; set; }

    /// <summary>Tick the climber was first found missing, or 0.</summary>
    public ulong AbsentSinceTick { get; set; }

    /// <summary>Set by a death or a leave; the tower step ends the run.</summary>
    public TowerEndReason PendingEnd { get; set; }

    public int MonstersLeft { get; set; }

    public int SentMonstersLeft { get; set; } = -1;

    public int SentSecondsLeft { get; set; } = -1;
}
