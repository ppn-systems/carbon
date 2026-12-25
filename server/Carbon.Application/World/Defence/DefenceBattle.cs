// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Defence;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Defence;

/// <summary>One running base defence battle around a guard post (ADR-096). Lives only in memory.</summary>
internal sealed class DefenceBattle(int postX, int postY, ulong ownerId, Guid characterId, int level, DefenceRules rules)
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

    /// <summary>Gets where the battle stands in time.</summary>
    public RaidClock Clock { get; } = new(rules);

    /// <summary>Gets the battle monsters still alive.</summary>
    public List<Entity> Monsters { get; } = new(64);

    /// <summary>Gets the anchors of the structures broken so far.</summary>
    public List<(int X, int Y)> Broken { get; } = new(16);
}
