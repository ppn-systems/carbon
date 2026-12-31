// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>One creature with what its kills have taught, and how much of each list that lets show.</summary>
internal readonly record struct CreatureStudy(MonsterDefinition Monster, CodexMonsterKnowledge Knows)
{
    /// <summary>Gets how many places show: none while the traits are not known.</summary>
    public int Places => this.Knows.Traits ? this.Monster.PreferredBiomes.Count : 0;

    public static CreatureStudy Of(IWorldReadModel world, MonsterDefinition monster) =>
        new(monster, CodexMonsterKnowledge.Of(world, monster));

    /// <summary>The drops the server has told; none while they are not known.</summary>
    public ReadOnlySpan<ushort> Drops(IWorldReadModel world) =>
        this.Knows.Drops ? world.Codex.View.GetUnlockedDrops(this.Monster.ArchetypeId) : default;
}
