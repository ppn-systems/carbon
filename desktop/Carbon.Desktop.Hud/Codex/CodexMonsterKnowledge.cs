// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>How much the kills of one monster have taught (ADR-079): a boss tells all on the first.</summary>
internal readonly record struct CodexMonsterKnowledge(uint Kills, bool Boss, bool Creative)
{
    public const int TierTwoKills = 5;
    public const int TierThreeKills = 10;

    public bool Seen => this.Creative || this.Kills >= 1U;

    public bool Traits => this.Creative || this.Kills >= TierTwoKills || (this.Boss && this.Kills >= 1U);

    public bool Drops => this.Creative || this.Kills >= TierThreeKills || (this.Boss && this.Kills >= 1U);

    public static CodexMonsterKnowledge Of(IWorldReadModel world, MonsterDefinition monster) =>
        new(world.Codex.GetKillCount(monster.ArchetypeId), monster.IsBoss, world.IsLocalPlayerCreative);
}
