// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures;
using Carbon.Desktop.Hud.Codex.Bestiary;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The way of knowledge: the kills that open something (<see cref="BestiaryTiers"/>) and which is next.</summary>
internal readonly record struct KnowledgeWay(CodexMonsterKnowledge Knows)
{
    /// <summary>Gets the kills the way ends at: a boss has the one mark it needs.</summary>
    public int End => this.Knows.Boss ? BestiaryTiers.BossKills : BestiaryTiers.DropsKills;

    public int Marks => this.Knows.Boss ? 1 : 3;

    public float Share => this.Knows.Drops ? 1f : (float)this.Knows.Kills / this.End;

    /// <summary>Gets the language key of the line under the gauge.</summary>
    public string Key => this.Knows.Drops ? "codex.knowledge.done"
        : this.Knows.Boss ? "codex.knowledge.all"
        : this.Knows.Traits ? "codex.knowledge.drops"
        : "codex.knowledge.values";

    /// <summary>Gets the number in that line: kills still to go, or the kills made once all is known.</summary>
    public uint Count => this.Knows.Drops ? this.Knows.Kills
        : this.Knows.Boss ? BestiaryTiers.BossKills - this.Knows.Kills
        : (uint)(this.Knows.Traits ? BestiaryTiers.DropsKills : BestiaryTiers.ValuesKills) - this.Knows.Kills;

    /// <summary>Gets where mark <paramref name="index"/> stands, as a share of the way.</summary>
    public float Mark(int index) => this.Knows.Boss || index >= 2 ? 1f
        : (index == 0 ? 1f : BestiaryTiers.ValuesKills) / BestiaryTiers.DropsKills;
}
