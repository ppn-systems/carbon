// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Rift;
using Carbon.Items.Tower;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;

namespace Carbon.App.Hud.Codex.Places;

/// <summary>The places of the codex, one row each, in the order of their cells.</summary>
internal static class CodexPlaces
{
    private const ushort TowerKeeper = 213;
    private const ushort RiftKeeper = 214;

    public static readonly CodexPlace[] All =
    [
        Village("river_village", MapLandmarkKind.RiverVillage, BiomeKind.LushPlains, StructureKind.WoodWall, StructureKind.WoodDoor, MapPropKind.OakTree),
        Village("desert_village", MapLandmarkKind.DesertVillage, BiomeKind.DuneDesert, StructureKind.SandstoneWall, StructureKind.MarketStall, MapPropKind.PalmTree),
        Village("snow_village", MapLandmarkKind.SnowVillage, BiomeKind.FrozenTundra, StructureKind.WoodWall, StructureKind.WoodDoor, MapPropKind.SnowPine),
        Village("swamp_village", MapLandmarkKind.SwampVillage, BiomeKind.MistySwamp, StructureKind.PlankDeck, StructureKind.WoodDoor, MapPropKind.WillowTree),
        Seen("mountain_shrine", MapLandmarkKind.MountainShrine,
            new(BiomeKind.AlpinePeaks, CodexStamp.Of(MapPropKind.Boulder, 0.6f, 1.6f), CodexStamp.Of(MapPropKind.AncientShrine, 2f, 2f))),
        new("waystone", new(BiomeKind.LushPlains, CodexStamp.Of(StructureKind.Waystone, 0f, 0f))),
        Seen("balloon", MapLandmarkKind.Balloon, new(BiomeKind.LushPlains, CodexStamp.Of(StructureKind.AirshipBalloon, 0f, 0f))),
        new("skyhaven", new(
            BiomeKind.SkyAbyss, CodexStamp.Of(StructureKind.AirshipBalloon, 0f, 0f), CodexStamp.Of(StructureKind.Mailbox, 2.2f, 0.4f),
            CodexStamp.Of(StructureKind.Waystone, 3.2f, 0.4f))),
        Mine("stone_mine", MineKind.Stone, BiomeKind.LushPlains, MapPropKind.IronVein, MapPropKind.CopperVein),
        Mine("frost_mine", MineKind.Frost, BiomeKind.FrozenTundra, MapPropKind.IcicleCluster, MapPropKind.SilverVein),
        Mine("sand_mine", MineKind.Sand, BiomeKind.DuneDesert, MapPropKind.BuriedPillar, MapPropKind.GoldVein),
        Mine("bog_mine", MineKind.Bog, BiomeKind.MistySwamp, MapPropKind.GlowCaps, MapPropKind.CoalDeposit),
        Mine("ember_mine", MineKind.Ember, BiomeKind.VolcanicAshland, MapPropKind.EmberVent, MapPropKind.EmberiteVein),
        Seen("motherlode", MapLandmarkKind.Motherlode, new(BiomeKind.Cavern, CodexStamp.Of(MapPropKind.Motherlode, 0f, 0f))),
        Seen("deep_shaft", MapLandmarkKind.DeepShaft, new(
            BiomeKind.Cavern, CodexStamp.Of(StructureKind.DeepShaft, 1f, 0.4f), CodexStamp.Of(MapPropKind.StalagmiteSpire, 0.2f, 1.4f),
            CodexStamp.Of(MapPropKind.Boulder, 2.9f, 1.9f))),
        new("underworld", new(
            BiomeKind.GlowcapForest, CodexStamp.Of(MapPropKind.GiantGlowcap, 0.8f, 1.8f), CodexStamp.Of(MapPropKind.CrystalSpire, 2.2f, 1.6f),
            CodexStamp.Of(MapPropKind.CinderChimney, 3.4f, 1.9f), CodexStamp.Of(MapPropKind.LightReeds, 0.1f, 2.4f))),
        Seen("deep_ascent", MapLandmarkKind.DeepAscent, new(
            BiomeKind.CrystalForest, CodexStamp.Of(StructureKind.DeepAscent, 1f, 0.4f), CodexStamp.Of(MapPropKind.CrystalFan, 0.4f, 1.9f),
            CodexStamp.Of(MapPropKind.StalagmiteSpire, 2.9f, 1.8f))),
        Seen("left_home", MapLandmarkKind.LeftHome, new(
            BiomeKind.GlowcapForest, CodexStamp.Of(StructureKind.RuinedWall, 0f, 0f), CodexStamp.Of(StructureKind.OldChest, 1.4f, 0.8f),
            CodexStamp.Of(StructureKind.RuinedWall, 2.8f, 0f))),
        Seen("miners_camp", MapLandmarkKind.MinersCamp, new(
            BiomeKind.CrystalForest, CodexStamp.Of(StructureKind.Campfire, 1.4f, 0.4f), CodexStamp.Of(StructureKind.MinerCache, 0f, 0.6f),
            CodexStamp.Of(StructureKind.SupplyCrates, 2.8f, 0.8f))),
        new("root_temple", new(
            BiomeKind.SeaOfFire, CodexStamp.Of(StructureKind.StandingTorch, 0f, 0.4f), CodexStamp.Of(StructureKind.AltarSlab, 1.4f, 0.8f),
            CodexStamp.Of(StructureKind.StandingTorch, 2.8f, 0.4f)))
        {
            Marks = [MapLandmarkKind.RootTemple, MapLandmarkKind.GreatTemple],
            Counted = true,
        },
        Outpost("gnoll_camp", OutpostKind.GnollCamp, BiomeKind.LushPlains, StructureKind.GnollTent, StructureKind.SharpStake),
        Outpost("broken_watchtower", OutpostKind.BrokenWatchtower, BiomeKind.FrozenTundra, StructureKind.RuinedWall, StructureKind.Rubble),
        Outpost("ashen_altar", OutpostKind.AshenAltar, BiomeKind.MistySwamp, StructureKind.RunedStone, StructureKind.AltarSlab),
        Seen("inn", MapLandmarkKind.Inn, new(
            BiomeKind.RedMesa, CodexStamp.Of(StructureKind.WoodWall, 0f, 0f), CodexStamp.Of(StructureKind.WoodDoor, 1f, 0f),
            CodexStamp.Of(StructureKind.WoodWall, 2f, 0f), CodexStamp.Of(StructureKind.InnSign, 3f, 0.4f))),
        Seen("lighthouse", MapLandmarkKind.Lighthouse, new(
            BiomeKind.BeachSand, CodexStamp.Of(StructureKind.Lighthouse, 0f, 0f), CodexStamp.Of(StructureKind.MooringPost, 3.2f, 1.2f))),
        Seen("hot_spring", MapLandmarkKind.HotSpring, new(
            BiomeKind.FrozenTundra, CodexStamp.Of(StructureKind.HotSpring, 0f, 0f), CodexStamp.Of(StructureKind.SpringLantern, 3.2f, 0.4f))),
        Seen("shipwreck", MapLandmarkKind.Shipwreck, new(BiomeKind.DeepOcean, CodexStamp.Of(StructureKind.Shipwreck, 0f, 0f))),
        Seen("sunken_temple", MapLandmarkKind.SunkenTemple, new(BiomeKind.DeepOcean, CodexStamp.Of(StructureKind.SunkenTemple, 0f, 0f))),
        Seen("keeper_lair", MapLandmarkKind.KeeperLair, new(
            BiomeKind.SeaOfFire, CodexStamp.Of(MapPropKind.BasaltPillar, 0f, 0.4f), CodexStamp.Of(MapPropKind.SoulBrazier, 1.6f, 1.4f),
            CodexStamp.Of(MapPropKind.BasaltPillar, 3f, 0.4f))),
        new("challenge_tower", new(
            BiomeKind.SkyAbyss, CodexStamp.Of(StructureKind.StoneWall, 0f, 0f), CodexStamp.Of(StructureKind.StoneWall, 2f, 0f),
            CodexStamp.Person(TowerKeeper, 1.5f, 1.8f)))
        {
            Numbers = [new TextArg("milestone", TowerRules.ChestFloors)],
        },
        new("rift", new(
            BiomeKind.SkyAbyss, CodexStamp.Of(StructureKind.RunedStone, 0f, 0.4f), CodexStamp.Of(StructureKind.RunedStone, 2f, 0.4f),
            CodexStamp.Person(RiftKeeper, 1.5f, 2f)))
        {
            Numbers =
            [
                new TextArg("rooms", RiftRules.MonsterRooms), new TextArg("members", RiftRules.MaxMembers),
                new TextArg("minutes", RiftRules.ClockMinutes), new TextArg("tiers", RiftRules.MaxTier),
            ],
        },
    ];

    private static CodexPlace Seen(string id, MapLandmarkKind mark, CodexScene scene) => new(id, scene) { Marks = [mark], Counted = true };

    // A front of two walls with what stands between them, and a tree of the land beside.
    private static CodexPlace Village(
        string id, MapLandmarkKind mark, BiomeKind ground, StructureKind wall, StructureKind middle, MapPropKind tree) =>
        Seen(id, mark, new CodexScene(
            ground, CodexStamp.Of(tree, 3.8f, 1.2f), CodexStamp.Of(wall, 0f, 0.4f), CodexStamp.Of(middle, 1f, 0.4f),
            CodexStamp.Of(wall, middle == StructureKind.MarketStall ? 3f : 2f, 0.4f), CodexStamp.Of(StructureKind.VillageSign, 0.4f, 1.5f)));

    private static CodexPlace Mine(string id, MineKind kind, BiomeKind ground, MapPropKind left, MapPropKind right) =>
        new(id, new CodexScene(
            ground, CodexStamp.Of(StructureKind.CaveEntrance, 1f, 0f), CodexStamp.Of(left, 0.4f, 1.8f), CodexStamp.Of(right, 2.8f, 1.8f)))
        {
            Marks = [MapLandmarkKind.CaveEntrance, MapLandmarkKind.CaveExit, MapLandmarkKind.DeepShaft, MapLandmarkKind.DeepAscent],
            Mine = kind,
        };

    private static CodexPlace Outpost(string id, OutpostKind kind, BiomeKind ground, StructureKind left, StructureKind right) =>
        new(id, new CodexScene(
            ground, CodexStamp.Of(left, 0f, 0.4f), CodexStamp.Of(StructureKind.WarBanner, 1.6f, 0.2f), CodexStamp.Of(right, 2.8f, 0.8f)))
        {
            Marks = [MapLandmarkKind.OutpostHeld, MapLandmarkKind.OutpostFreed],
            Outpost = kind,
        };
}
