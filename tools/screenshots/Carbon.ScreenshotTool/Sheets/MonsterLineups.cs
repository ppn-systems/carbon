// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One monster of a band page: its rig, its attack clip and effect, and what it drops (empty when the page names none).</summary>
internal readonly record struct BandMonster(ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop);

/// <summary>The monsters of the band pages.</summary>
internal static class MonsterLineups
{
    public static readonly BandMonster[] Core =
    [
        Named(WorldActorCatalog.WildSlime, "attack_leap", ActionAnimationKind.MonsterStrike),
        Named(WorldActorCatalog.FrostWolf, "attack_leap", ActionAnimationKind.MonsterStrike),
        Named(WorldActorCatalog.SkeletonArcher, "attack_bow", ActionAnimationKind.MonsterBowShot),
        Named(WorldActorCatalog.RockGolem, "attack_slam", ActionAnimationKind.MonsterHeavySlam),
        Named(WorldActorCatalog.AshWraith, "attack_spell", ActionAnimationKind.MonsterSpellCast),
        Named(WorldActorCatalog.OrcShaman, "attack_cast", ActionAnimationKind.MonsterSpellCast),
        Named(WorldActorCatalog.CrimsonDemon, "attack_slam", ActionAnimationKind.MonsterHeavySlam),
    ];

    // Biome signature monsters (archetypes 118-125 are data-only, so names and drops are listed here).
    public static readonly BandMonster[] Biome =
    [
        new(118, "attack_leap", ActionAnimationKind.MonsterStrike, "Thornback Boar", "Boar Hide"),
        new(119, "attack_spell", ActionAnimationKind.MonsterHeavySlam, "Moss Warden", "Heartwood"),
        new(120, "attack_leap", ActionAnimationKind.MonsterStrike, "Bog Lurker", "Lurker Hide"),
        new(121, "attack_cast", ActionAnimationKind.MonsterSpellCast, "Dune Scorpion", "Chitin Plate"),
        new(122, "attack_leap", ActionAnimationKind.MonsterStrike, "Shade Panther", "Shade Pelt"),
        new(123, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Bloom Moth", "Moth Dust"),
        new(124, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Cinder Salamander", "Salamander Scale"),
        new(125, "attack_cast", ActionAnimationKind.MonsterBowShot, "Storm Harpy", "Storm Feather"),
    ];

    // Round 4 monsters (archetypes 129-137, data-only), split over two bands of one page.
    public static readonly BandMonster[] Round4Upper =
    [
        new(129, "attack_leap", ActionAnimationKind.MonsterStrike, "Tide Reaver", "Reaver Shell"),
        new(130, "attack", ActionAnimationKind.MonsterStrike, "Sand Crawler", "Slime Gel"),
        new(131, "attack_leap", ActionAnimationKind.MonsterStrike, "Stalker Hound", "Hound Fang"),
        new(132, "attack_leap", ActionAnimationKind.MonsterHeavySlam, "Gnoll Raider", "Gnoll Hide"),
        new(133, "attack_cast", ActionAnimationKind.MonsterBowShot, "Gnoll Trapper", "Gnoll Hide"),
    ];

    public static readonly BandMonster[] Round4Lower =
    [
        new(134, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Dust Djinn", "Djinn Ember"),
        new(135, "attack_leap", ActionAnimationKind.MonsterStrike, "Sand Wyrm", "Wyrm Scale"),
        new(136, "attack_spell", ActionAnimationKind.MonsterHeavySlam, "Tundra Yeti", "Yeti Fur"),
        new(137, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Reef Siren", "Siren Scale"),
        new(WorldActorCatalog.DeathKnight, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Death Knight", "Bone Shard"),
    ];

    private static BandMonster Named(ushort archetypeId, string attackClip, ActionAnimationKind vfxKind) =>
        new(archetypeId, attackClip, vfxKind, WorldActorCatalog.GetMonsterSpec(archetypeId).Name, string.Empty);
}
