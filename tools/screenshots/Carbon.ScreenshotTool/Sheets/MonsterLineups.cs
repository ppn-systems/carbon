// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One monster of a band page: its rig, the way of the strike it shows, and what it drops (empty when the page names none).</summary>
internal readonly record struct BandMonster(ushort ArchetypeId, BlowWay Way, string Name, string Drop);

/// <summary>The monsters of the band pages.</summary>
internal static class MonsterLineups
{
    public static readonly BandMonster[] Core =
    [
        Named(WorldActorCatalog.WildSlime, BlowWay.Leap),
        Named(WorldActorCatalog.FrostWolf, BlowWay.Leap),
        Named(WorldActorCatalog.SkeletonArcher, BlowWay.Shot),
        Named(WorldActorCatalog.RockGolem, BlowWay.Slam),
        Named(WorldActorCatalog.AshWraith, BlowWay.Spell),
        Named(WorldActorCatalog.OrcShaman, BlowWay.Shot),
        Named(WorldActorCatalog.CrimsonDemon, BlowWay.Leap),
    ];

    // Biome signature monsters (archetypes 118-125 are data-only, so names and drops are listed here).
    public static readonly BandMonster[] Biome =
    [
        new(118, BlowWay.Leap, "Thornback Boar", "Boar Hide"),
        new(119, BlowWay.Slam, "Moss Warden", "Heartwood"),
        new(120, BlowWay.Leap, "Bog Lurker", "Lurker Hide"),
        new(121, BlowWay.Spell, "Dune Scorpion", "Chitin Plate"),
        new(122, BlowWay.Leap, "Shade Panther", "Shade Pelt"),
        new(123, BlowWay.Spell, "Bloom Moth", "Moth Dust"),
        new(124, BlowWay.Spell, "Cinder Salamander", "Salamander Scale"),
        new(125, BlowWay.Shot, "Storm Harpy", "Storm Feather"),
    ];

    // Round 4 monsters (archetypes 129-137, data-only), split over two bands of one page.
    public static readonly BandMonster[] Round4Upper =
    [
        new(129, BlowWay.Leap, "Tide Reaver", "Reaver Shell"),
        new(130, BlowWay.Swing, "Sand Crawler", "Slime Gel"),
        new(131, BlowWay.Leap, "Stalker Hound", "Hound Fang"),
        new(132, BlowWay.Leap, "Gnoll Raider", "Gnoll Hide"),
        new(133, BlowWay.Shot, "Gnoll Trapper", "Gnoll Hide"),
    ];

    public static readonly BandMonster[] Round4Lower =
    [
        new(134, BlowWay.Spell, "Dust Djinn", "Djinn Ember"),
        new(135, BlowWay.Leap, "Sand Wyrm", "Wyrm Scale"),
        new(136, BlowWay.Slam, "Tundra Yeti", "Yeti Fur"),
        new(137, BlowWay.Spell, "Reef Siren", "Siren Scale"),
        new(WorldActorCatalog.DeathKnight, BlowWay.Spell, "Death Knight", "Bone Shard"),
    ];

    private static BandMonster Named(ushort archetypeId, BlowWay way) =>
        new(archetypeId, way, WorldActorCatalog.GetMonsterSpec(archetypeId).Name, string.Empty);
}
