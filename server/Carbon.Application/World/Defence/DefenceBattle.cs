// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Defence;

/// <summary>One running base defence battle around a guard post (ADR-096). Lives only in memory.</summary>
internal sealed class DefenceBattle(int postX, int postY, ulong ownerId, Guid characterId, int level)
{
    /// <summary>Gets the guard post tile X.</summary>
    public int PostX { get; } = postX;

    /// <summary>Gets the guard post tile Y.</summary>
    public int PostY { get; } = postY;

    /// <summary>Gets the owner of the plot.</summary>
    public ulong OwnerId { get; } = ownerId;

    /// <summary>Gets who blew the war horn.</summary>
    public Guid CharacterId { get; } = characterId;

    /// <summary>Gets the monster level of the battle.</summary>
    public int Level { get; } = level;

    /// <summary>Gets or sets the running wave, from 0.</summary>
    public int Wave { get; set; }

    /// <summary>Gets or sets the ticks since the battle started.</summary>
    public ulong Ticks { get; set; }

    /// <summary>Gets or sets the seconds the running wave has lasted.</summary>
    public int WaveSeconds { get; set; }

    /// <summary>Gets or sets the seconds in a row with no entitled player in range.</summary>
    public int AbsentSeconds { get; set; }

    /// <summary>Gets the battle monsters still alive.</summary>
    public List<Entity> Monsters { get; } = new(64);

    /// <summary>Gets the anchors of the structures broken so far.</summary>
    public List<(int X, int Y)> Broken { get; } = new(16);
}
