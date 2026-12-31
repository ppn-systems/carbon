// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>How much the kills of one monster have taught (ADR-079): a boss tells all on the first.</summary>
internal readonly record struct CodexMonsterKnowledge(uint Kills, bool Boss, bool Creative)
{
    public bool Seen => this.Creative || this.Kills >= 1U;

    public bool Traits => this.Creative || BestiaryTiers.KnowsValues(this.Kills, this.Boss);

    public bool Drops => this.Creative || BestiaryTiers.KnowsDrops(this.Kills, this.Boss);

    public static CodexMonsterKnowledge Of(IWorldCombatView combat, ICodexSession codex, MonsterDefinition monster) =>
        new(codex.View.GetKillCount(monster.ArchetypeId), monster.IsBoss, combat.IsLocalPlayerCreative);
}
