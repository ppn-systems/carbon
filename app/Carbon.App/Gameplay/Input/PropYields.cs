// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// The item each breakable prop yields, by code, without the bonus. The harvest table of <c>props.json</c> also holds the
/// drop chances, so it is server-only (ADR-040): the client keeps this list, and a test holds it against the table.
/// </summary>
internal static class PropYields
{
    private static readonly FrozenDictionary<MapPropKind, string> s_codes = new Dictionary<MapPropKind, string>
    {
        [MapPropKind.OakTree] = "wood_log",
        [MapPropKind.PineTree] = "wood_log",
        [MapPropKind.SnowPine] = "wood_log",
        [MapPropKind.PalmTree] = "wood_log",
        [MapPropKind.BirchTree] = "wood_log",
        [MapPropKind.WillowTree] = "wood_log",
        [MapPropKind.AcaciaTree] = "wood_log",
        [MapPropKind.CherryBlossomTree] = "wood_log",
        [MapPropKind.DeadTree] = "wood_log",
        [MapPropKind.Boulder] = "stone_chunk",
        [MapPropKind.GreatRock] = "stone_chunk",
        [MapPropKind.CrackedWall] = "stone_chunk",
        [MapPropKind.BasaltPillar] = "stone_chunk",
        [MapPropKind.CoalDeposit] = "coal",
        [MapPropKind.CopperVein] = "copper_ore",
        [MapPropKind.IronVein] = "iron_ore",
        [MapPropKind.SilverVein] = "silverthorn_ore",
        [MapPropKind.GoldVein] = "gold_ore",
        [MapPropKind.EmberiteVein] = "emberite_ore",
        [MapPropKind.StarfallVein] = "starfall_ore",
        [MapPropKind.CrystalCluster] = "mana_crystal",
        [MapPropKind.GlacialCrystal] = "mana_crystal",
        [MapPropKind.Cactus] = "cactus_fiber",
        [MapPropKind.Bush] = "berries",
        [MapPropKind.MushroomCluster] = "wild_mushroom",
        [MapPropKind.DryBush] = "plant_fiber",
        [MapPropKind.DuneGrass] = "plant_fiber",
        [MapPropKind.LooseStones] = "stone_chunk",
        [MapPropKind.FallenBranch] = "wood_log",
        [MapPropKind.BonePile] = "bone_shard",
        [MapPropKind.CobwebCluster] = "silk_thread",
        [MapPropKind.StalagmiteSpire] = "stone_chunk",
        [MapPropKind.FloorSpikeTrap] = "iron_nails",
        [MapPropKind.ToxicSporeVent] = "wild_mushroom",
        [MapPropKind.FrostRimeTrap] = "stone_chunk",
        [MapPropKind.SandBladeTrap] = "iron_nails",
        [MapPropKind.EmberVent] = "coal",
        [MapPropKind.GlowcapBed] = "lumen_cap",
        [MapPropKind.PearlClam] = "black_pearl",
        [MapPropKind.GeodeBoulder] = "rough_gem",
        [MapPropKind.ResonantVein] = "resonant_shard",
        [MapPropKind.SlagheartVein] = "slagheart",
    }.ToFrozenDictionary();

    /// <summary>Gets the items by prop.</summary>
    public static IReadOnlyDictionary<MapPropKind, string> All => s_codes;
}
