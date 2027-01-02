// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;

namespace Carbon.App.Abstractions.World.Economy;

/// <summary>
/// Where every raw material comes from, by item code, and the "Found" line saying so. Loot, fishing and trader tables
/// are server-only, so the client names places and monsters from this list and never a rate. Every material a monster
/// drops names one to three species; tests check that and each entry against the shipped config.
/// </summary>
public static class ItemSources
{
    private static readonly FrozenDictionary<string, ItemSource[]> s_sources = new Dictionary<string, ItemSource[]>(StringComparer.Ordinal)
    {
        ["abyss_angler"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["abyssal_coelacanth"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["ash_lungfish"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["blindfin"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["broken_bottle"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["canopy_arowana"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["clay_sturgeon"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["ember_snapper"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["frost_salmon"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["gilded_koi"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["golden_mudskipper"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["ice_smelt"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["ironfin_trout"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["lantern_pike"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["leviathan_oarfish"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["magma_bream"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["meadow_carp"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["mire_catfish"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["mossback_trout"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["oasis_tilapia"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["old_boot"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["pale_eel"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["petal_loach"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["reef_snapper"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["rotten_food"] = [new(ItemSourceKind.Spoilage, "", "found.spoilage")],
        ["rusty_can"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["snow_char"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["sodden_branch"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["starlight_marlin"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["amber_sap"] = [new(ItemSourceKind.Monster, "moss_warden", "monster.moss_warden.name"), new(ItemSourceKind.Monster, "elder_rootwarden", "monster.elder_rootwarden.name")],
        ["arcane_dust"] = [new(ItemSourceKind.Monster, "bloom_moth", "monster.bloom_moth.name"), new(ItemSourceKind.Monster, "crypt_spider", "monster.crypt_spider.name"), new(ItemSourceKind.Monster, "dust_djinn", "monster.dust_djinn.name")],
        ["ash_essence"] = [new(ItemSourceKind.Monster, "ash_wraith", "monster.ash_wraith.name")],
        ["beast_pelt"] = [new(ItemSourceKind.Monster, "plains_stalker_hound", "monster.plains_stalker_hound.name"), new(ItemSourceKind.Monster, "gnoll_raider", "monster.gnoll_raider.name"), new(ItemSourceKind.Monster, "frost_wolf", "monster.frost_wolf.name")],
        ["berries"] = [new(ItemSourceKind.Prop, "bush", "found.prop.bushes"), new(ItemSourceKind.Trader, "provisioner", "found.trader.provisioner")],
        ["berry_herb"] = [new(ItemSourceKind.Trader, "merchant", "found.trader.merchant")],
        ["black_pearl"] = [new(ItemSourceKind.Prop, "pearlClam", "found.prop.pearl_clams")],
        ["blood_vial"] = [new(ItemSourceKind.Monster, "shade_panther", "monster.shade_panther.name"), new(ItemSourceKind.Monster, "blood_bat", "monster.blood_bat.name")],
        ["boar_hide"] = [new(ItemSourceKind.Monster, "thornback_boar", "monster.thornback_boar.name")],
        ["boar_tusk"] = [new(ItemSourceKind.Monster, "thornback_boar", "monster.thornback_boar.name")],
        ["bone"] = [new(ItemSourceKind.Prop, "bonePile", "found.prop.bone_piles"), new(ItemSourceKind.Monster, "skeleton_archer", "monster.skeleton_archer.name"), new(ItemSourceKind.Monster, "death_knight", "monster.death_knight.name")],
        ["bone_dust"] = [new(ItemSourceKind.Monster, "skeleton_archer", "monster.skeleton_archer.name"), new(ItemSourceKind.Monster, "bone_stalker", "monster.bone_stalker.name"), new(ItemSourceKind.Monster, "death_knight", "monster.death_knight.name")],
        ["bone_shard"] = [new(ItemSourceKind.Monster, "skeleton_archer", "monster.skeleton_archer.name"), new(ItemSourceKind.Monster, "bone_stalker", "monster.bone_stalker.name"), new(ItemSourceKind.Monster, "death_knight", "monster.death_knight.name")],
        ["cactus_fiber"] = [new(ItemSourceKind.Prop, "cactus", "found.prop.cacti"), new(ItemSourceKind.Trader, "merchant", "found.trader.merchant")],
        ["carrot"] = [new(ItemSourceKind.Farming, "carrot", "found.farming")],
        ["chitin_plate"] = [new(ItemSourceKind.Monster, "dune_scorpion", "monster.dune_scorpion.name"), new(ItemSourceKind.Monster, "sand_wyrm", "monster.sand_wyrm.name"), new(ItemSourceKind.Monster, "sun_scarab_pharaoh", "monster.sun_scarab_pharaoh.name")],
        ["cinder_gland"] = [new(ItemSourceKind.Monster, "cinder_salamander", "monster.cinder_salamander.name")],
        ["cleansing_scroll"] = [new(ItemSourceKind.Monster, "orc_warlord", "monster.orc_warlord.name")],
        ["coal"] = [new(ItemSourceKind.Prop, "coalDeposit", "found.prop.coal_deposits"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["copper_ore"] = [new(ItemSourceKind.Prop, "copperVein", "found.prop.copper_veins"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["crab_shell"] = [new(ItemSourceKind.Monster, "shore_crab", "monster.shore_crab.name"), new(ItemSourceKind.Monster, "gloom_snapper", "monster.gloom_snapper.name")],
        ["crude_iron"] = [new(ItemSourceKind.Monster, "orc_shaman", "monster.orc_shaman.name"), new(ItemSourceKind.Monster, "orc_warlord", "monster.orc_warlord.name")],
        ["deep_grouper"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["demon_ember"] = [new(ItemSourceKind.Monster, "crimson_demon", "monster.crimson_demon.name"), new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name")],
        ["demon_horn"] = [new(ItemSourceKind.Monster, "crimson_demon", "monster.crimson_demon.name"), new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name")],
        ["djinn_ember"] = [new(ItemSourceKind.Monster, "dust_djinn", "monster.dust_djinn.name")],
        ["ectoplasm"] = [new(ItemSourceKind.Monster, "ash_wraith", "monster.ash_wraith.name"), new(ItemSourceKind.Monster, "drift_jelly", "monster.drift_jelly.name"), new(ItemSourceKind.Monster, "abyss_gazer", "monster.abyss_gazer.name")],
        ["eel_skin"] = [new(ItemSourceKind.Monster, "abyss_eel", "monster.abyss_eel.name")],
        ["ember_shard"] = [new(ItemSourceKind.Monster, "crimson_demon", "monster.crimson_demon.name"), new(ItemSourceKind.Monster, "cinder_salamander", "monster.cinder_salamander.name")],
        ["emberite_ore"] = [new(ItemSourceKind.Prop, "emberiteVein", "found.prop.emberite_veins")],
        ["enchant_scroll_ancient"] = [new(ItemSourceKind.Monster, "glacial_titan", "monster.glacial_titan.name"), new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name"), new(ItemSourceKind.Monster, "abyss_leviathan", "monster.abyss_leviathan.name")],
        ["enchant_scroll_greater"] = [new(ItemSourceKind.Monster, "glacial_titan", "monster.glacial_titan.name"), new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name"), new(ItemSourceKind.Monster, "abyss_leviathan", "monster.abyss_leviathan.name")],
        ["enchant_scroll_minor"] = [new(ItemSourceKind.Monster, "slime_king", "monster.slime_king.name"), new(ItemSourceKind.Monster, "orc_warlord", "monster.orc_warlord.name")],
        ["forge_ward_scroll"] = [new(ItemSourceKind.Monster, "slime_king", "monster.slime_king.name"), new(ItemSourceKind.Monster, "orc_warlord", "monster.orc_warlord.name"), new(ItemSourceKind.Trader, "blacksmith", "found.trader.blacksmith")],
        ["frost_heart"] = [new(ItemSourceKind.Monster, "glacial_titan", "monster.glacial_titan.name")],
        ["glowcap"] = [new(ItemSourceKind.Prop, "mushroomCluster", "found.prop.mushroom_clusters"), new(ItemSourceKind.Prop, "toxicSporeVent", "found.prop.spore_vents"), new(ItemSourceKind.Monster, "glowcap_brute", "monster.glowcap_brute.name")],
        ["gnoll_hide"] = [new(ItemSourceKind.Monster, "gnoll_raider", "monster.gnoll_raider.name"), new(ItemSourceKind.Monster, "gnoll_trapper", "monster.gnoll_trapper.name")],
        ["gold_ore"] = [new(ItemSourceKind.Prop, "goldVein", "found.prop.gold_veins"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["harpy_talon"] = [new(ItemSourceKind.Monster, "storm_harpy", "monster.storm_harpy.name"), new(ItemSourceKind.Monster, "tempest_roc", "monster.tempest_roc.name")],
        ["heartwood"] = [new(ItemSourceKind.Monster, "moss_warden", "monster.moss_warden.name"), new(ItemSourceKind.Monster, "elder_rootwarden", "monster.elder_rootwarden.name")],
        ["hound_fang"] = [new(ItemSourceKind.Monster, "plains_stalker_hound", "monster.plains_stalker_hound.name"), new(ItemSourceKind.Monster, "kiln_hound", "monster.kiln_hound.name")],
        ["hydra_fang"] = [new(ItemSourceKind.Monster, "tidecaller_hydra", "monster.tidecaller_hydra.name")],
        ["iron_ore"] = [new(ItemSourceKind.Prop, "ironVein", "found.prop.iron_veins"), new(ItemSourceKind.Monster, "rock_golem", "monster.rock_golem.name"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["leather"] = [new(ItemSourceKind.Monster, "thornback_boar", "monster.thornback_boar.name"), new(ItemSourceKind.Monster, "tide_reaver", "monster.tide_reaver.name"), new(ItemSourceKind.Monster, "tidecaller_hydra", "monster.tidecaller_hydra.name")],
        ["leviathan_scale"] = [new(ItemSourceKind.Monster, "abyss_leviathan", "monster.abyss_leviathan.name")],
        ["lumen_cap"] = [new(ItemSourceKind.Prop, "glowcapBed", "found.prop.glowcap_beds")],
        ["lurker_hide"] = [new(ItemSourceKind.Monster, "bog_lurker", "monster.bog_lurker.name"), new(ItemSourceKind.Monster, "mire_matriarch", "monster.mire_matriarch.name")],
        ["mana_crystal"] = [new(ItemSourceKind.Monster, "ash_wraith", "monster.ash_wraith.name"), new(ItemSourceKind.Monster, "abyss_gazer", "monster.abyss_gazer.name"), new(ItemSourceKind.Monster, "glacial_titan", "monster.glacial_titan.name")],
        ["matriarch_gland"] = [new(ItemSourceKind.Monster, "mire_matriarch", "monster.mire_matriarch.name")],
        ["minnow"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["moon_eel"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["moonflower"] = [new(ItemSourceKind.Farming, "moonflower", "found.farming")],
        ["moth_dust"] = [new(ItemSourceKind.Monster, "bloom_moth", "monster.bloom_moth.name"), new(ItemSourceKind.Monster, "crypt_spider", "monster.crypt_spider.name")],
        ["mud_carp"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["orc_tusk"] = [new(ItemSourceKind.Monster, "orc_shaman", "monster.orc_shaman.name"), new(ItemSourceKind.Monster, "orc_warlord", "monster.orc_warlord.name")],
        ["overlord_horn"] = [new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name")],
        ["panther_claw"] = [new(ItemSourceKind.Monster, "shade_panther", "monster.shade_panther.name"), new(ItemSourceKind.Monster, "blood_bat", "monster.blood_bat.name")],
        ["pearl"] = [new(ItemSourceKind.Monster, "shore_crab", "monster.shore_crab.name")],
        ["pharaoh_ankh"] = [new(ItemSourceKind.Monster, "sun_scarab_pharaoh", "monster.sun_scarab_pharaoh.name")],
        ["plant_fiber"] = [new(ItemSourceKind.Prop, "dryBush", "found.prop.dry_bushes"), new(ItemSourceKind.Prop, "duneGrass", "found.prop.dune_grass"), new(ItemSourceKind.Monster, "wild_slime", "monster.wild_slime.name")],
        ["potato"] = [new(ItemSourceKind.Farming, "potato", "found.farming")],
        ["pumpkin"] = [new(ItemSourceKind.Farming, "pumpkin", "found.farming")],
        ["raw_meat"] = [new(ItemSourceKind.Monster, "frost_wolf", "monster.frost_wolf.name"), new(ItemSourceKind.Monster, "thornback_boar", "monster.thornback_boar.name"), new(ItemSourceKind.Trader, "provisioner", "found.trader.provisioner")],
        ["reaver_shell"] = [new(ItemSourceKind.Monster, "tide_reaver", "monster.tide_reaver.name"), new(ItemSourceKind.Monster, "tidecaller_hydra", "monster.tidecaller_hydra.name")],
        ["rift_shard"] = [new(ItemSourceKind.Rift, "", "found.rift")],
        ["resonant_shard"] = [new(ItemSourceKind.Prop, "resonantVein", "found.prop.resonant_veins")],
        ["river_perch"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["rootwarden_heart"] = [new(ItemSourceKind.Monster, "elder_rootwarden", "monster.elder_rootwarden.name")],
        ["rope"] = [new(ItemSourceKind.Monster, "skeleton_archer", "monster.skeleton_archer.name")],
        ["rough_gem"] = [new(ItemSourceKind.Prop, "geodeBoulder", "found.prop.geodes"), new(ItemSourceKind.Monster, "slime_king", "monster.slime_king.name"), new(ItemSourceKind.Monster, "crimson_overlord", "monster.crimson_overlord.name"), new(ItemSourceKind.Monster, "glacial_titan", "monster.glacial_titan.name")],
        ["salamander_scale"] = [new(ItemSourceKind.Monster, "cinder_salamander", "monster.cinder_salamander.name"), new(ItemSourceKind.Monster, "magma_tortoise", "monster.magma_tortoise.name")],
        ["scorpion_venom"] = [new(ItemSourceKind.Monster, "dune_scorpion", "monster.dune_scorpion.name"), new(ItemSourceKind.Monster, "sun_scarab_pharaoh", "monster.sun_scarab_pharaoh.name")],
        ["shade_pelt"] = [new(ItemSourceKind.Monster, "shade_panther", "monster.shade_panther.name"), new(ItemSourceKind.Monster, "blood_bat", "monster.blood_bat.name")],
        ["silk_thread"] = [new(ItemSourceKind.Monster, "crypt_spider", "monster.crypt_spider.name"), new(ItemSourceKind.Monster, "bloom_moth", "monster.bloom_moth.name"), new(ItemSourceKind.Monster, "prism_weaver", "monster.prism_weaver.name")],
        ["silver_herring"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["silverthorn_ore"] = [new(ItemSourceKind.Prop, "silverVein", "found.prop.silver_veins"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["siren_scale"] = [new(ItemSourceKind.Monster, "reef_siren", "monster.reef_siren.name")],
        ["slagheart"] = [new(ItemSourceKind.Prop, "slagheartVein", "found.prop.slagheart_veins")],
        ["slime_core"] = [new(ItemSourceKind.Monster, "wild_slime", "monster.wild_slime.name"), new(ItemSourceKind.Monster, "slime_king", "monster.slime_king.name"), new(ItemSourceKind.Monster, "drift_jelly", "monster.drift_jelly.name")],
        ["slime_gel"] = [new(ItemSourceKind.Monster, "wild_slime", "monster.wild_slime.name"), new(ItemSourceKind.Monster, "slime_king", "monster.slime_king.name")],
        ["slime_jelly"] = [new(ItemSourceKind.Monster, "wild_slime", "monster.wild_slime.name"), new(ItemSourceKind.Monster, "drift_jelly", "monster.drift_jelly.name")],
        ["starfall_ore"] = [new(ItemSourceKind.Prop, "starfallVein", "found.prop.starfall_veins")],
        ["stone_chunk"] = [new(ItemSourceKind.Prop, "boulder", "found.prop.boulders"), new(ItemSourceKind.Prop, "looseStones", "found.prop.loose_stones"), new(ItemSourceKind.Trader, "ore_broker", "found.trader.ore_broker")],
        ["stone_core"] = [new(ItemSourceKind.Monster, "rock_golem", "monster.rock_golem.name")],
        ["storm_feather"] = [new(ItemSourceKind.Monster, "storm_harpy", "monster.storm_harpy.name"), new(ItemSourceKind.Monster, "tempest_roc", "monster.tempest_roc.name"), new(ItemSourceKind.Monster, "pale_wader", "monster.pale_wader.name")],
        ["sun_bass"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["swamp_toxin"] = [new(ItemSourceKind.Monster, "bog_lurker", "monster.bog_lurker.name"), new(ItemSourceKind.Monster, "mire_matriarch", "monster.mire_matriarch.name"), new(ItemSourceKind.Monster, "spore_drifter", "monster.spore_drifter.name")],
        ["tempest_plume"] = [new(ItemSourceKind.Monster, "tempest_roc", "monster.tempest_roc.name")],
        ["tomato"] = [new(ItemSourceKind.Farming, "tomato", "found.farming")],
        ["torn_net"] = [new(ItemSourceKind.Fishing, "", "found.fishing")],
        ["warchief_banner"] = [new(ItemSourceKind.Monster, "gnoll_warchief", "monster.gnoll_warchief.name")],
        ["warden_sigil"] = [new(ItemSourceKind.Monster, "crypt_warden", "monster.crypt_warden.name"), new(ItemSourceKind.Monster, "root_fire_keeper", "monster.root_fire_keeper.name")],
        ["wheat"] = [new(ItemSourceKind.Farming, "wheat", "found.farming"), new(ItemSourceKind.Trader, "provisioner", "found.trader.provisioner")],
        ["wild_mushroom"] = [new(ItemSourceKind.Prop, "mushroomCluster", "found.prop.mushroom_clusters"), new(ItemSourceKind.Prop, "toxicSporeVent", "found.prop.spore_vents")],
        ["wolf_fang"] = [new(ItemSourceKind.Monster, "frost_wolf", "monster.frost_wolf.name")],
        ["wolf_pelt"] = [new(ItemSourceKind.Monster, "frost_wolf", "monster.frost_wolf.name")],
        ["wood_log"] = [new(ItemSourceKind.Prop, "oakTree", "found.prop.trees"), new(ItemSourceKind.Prop, "fallenBranch", "found.prop.fallen_branches"), new(ItemSourceKind.Trader, "general", "found.trader.general")],
        ["wyrm_scale"] = [new(ItemSourceKind.Monster, "sand_wyrm", "monster.sand_wyrm.name")],
        ["yeti_fur"] = [new(ItemSourceKind.Monster, "tundra_yeti", "monster.tundra_yeti.name")],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gets the sources of each raw material, by item code.</summary>
    public static IReadOnlyDictionary<string, ItemSource[]> All => s_sources;

    /// <summary>
    /// Builds the "Found" line of <paramref name="itemCode"/> in the current language; empty when the item has none. It
    /// allocates: a caller that draws it every frame keeps it until the item or the language changes.
    /// </summary>
    public static string Line(string itemCode)
    {
        ArgumentNullException.ThrowIfNull(itemCode);
        if (!s_sources.TryGetValue(itemCode, out ItemSource[]? sources))
        {
            return string.Empty;
        }

        string[] names = new string[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            names[i] = Name(in sources[i]);
        }

        return GameText.Format("found.line", new TextArg("sources", string.Join(", ", names)));
    }

    /// <summary>Gets the name of one source in the current language.</summary>
    public static string Name(in ItemSource source) =>
        source.Kind == ItemSourceKind.Monster ? GameText.MonsterName(source.Id, source.Id) : GameText.Get(source.NameKey);
}
