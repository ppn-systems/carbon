// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Audio;

/// <summary>Pure game-state → cue id tables (ADR-057). Returning <see langword="null"/> means "no sound".</summary>
internal static class WorldSoundCues
{
    /// <summary>Footstep cue for the surface under the hero: a floor tile wins over the biome.</summary>
    public static string StepCue(BiomeType biome, StructureType floor, SwimState swim)
    {
        if (swim != SwimState.Walking)
        {
            return "step_water";
        }

        if (floor is StructureType.WoodFloor or StructureType.PlankDeck or StructureType.WoodBridge)
        {
            return "step_wood";
        }

        if (floor == StructureType.StoneFloor)
        {
            return "step_stone";
        }

        return biome switch
        {
            BiomeType.BeachSand or BiomeType.DuneDesert or BiomeType.RedMesa => "step_sand",
            BiomeType.FrozenTundra => "step_snow",
            BiomeType.AlpinePeaks or BiomeType.VolcanicAshland or BiomeType.SkyAbyss => "step_stone",
            BiomeType.ShallowWater or BiomeType.DeepOcean or BiomeType.MistySwamp => "step_water",
            BiomeType.LushPlains or BiomeType.AncientForest or BiomeType.TropicalJungle or BiomeType.Savanna or BiomeType.BlossomWoods or _ => "step_grass",
        };
    }

    /// <summary>Cue for the start of a local action (swing per weapon, skill cast per element, eat, build).</summary>
    public static string? ActionCue(ActionAnimationKind kind, bool consumableIsDrink) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash => "combat_swing_sword",
        ActionAnimationKind.AxeChop => "combat_swing_axe",
        ActionAnimationKind.PickaxeMine => "combat_swing_pickaxe",
        ActionAnimationKind.Punch => "combat_swing_punch",
        ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot => "combat_bow_shot",
        ActionAnimationKind.StaffCast => "combat_staff_cast",
        ActionAnimationKind.ConsumeItem => consumableIsDrink ? AudioCueIds.Drink : AudioCueIds.Eat,
        ActionAnimationKind.PlaceStructure => AudioCueIds.BuildPlace,
        ActionAnimationKind.FlameBurst => "combat_skill_fire",
        ActionAnimationKind.LightningStrike => "combat_skill_lightning",
        ActionAnimationKind.ArcaneWave => "combat_skill_arcane",
        ActionAnimationKind.EarthSlam => "combat_skill_earth",
        ActionAnimationKind.ShadowDash => "combat_skill_shadow",
        ActionAnimationKind.GuardAegis => "combat_skill_guard",
        ActionAnimationKind.SelfAura => "combat_skill_nature",
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.MonsterBowShot or ActionAnimationKind.MonsterSpellCast or ActionAnimationKind.MonsterHeavySlam or _ => null,
    };

    /// <summary>Cue for a spawned VFX: boss telegraphs and remote skill casts by element. Plain impacts are silent.</summary>
    public static string? VfxCue(VfxClipId clip) => clip switch
    {
        VfxClipId.SymbolWarningSmall or VfxClipId.ChargeUpSmall => AudioCueIds.BossTelegraph,
        VfxClipId.ExplosionFlameSmall or VfxClipId.FireBurnSmall or VfxClipId.FireInfernoLarge or VfxClipId.InfernoCataclysm or VfxClipId.FireColumnPillar => "combat_skill_fire",
        VfxClipId.LightningBurstSmall or VfxClipId.LightningBurstLarge or VfxClipId.LightningStrikeLarge or VfxClipId.LightningAuraLarge or VfxClipId.SkyLightningBolt or VfxClipId.BlueLightningArc or VfxClipId.TwoColorStorm => "combat_skill_lightning",
        VfxClipId.WarpDashLarge or VfxClipId.ExplosionNovaLarge or VfxClipId.LightBurstLarge or VfxClipId.SpellAttackLarge => "combat_skill_arcane",
        VfxClipId.SmokeSlamLarge or VfxClipId.ShockwaveCircle or VfxClipId.ExplosionShockLarge or VfxClipId.ExplosionEpicLarge => "combat_skill_earth",
        VfxClipId.SpellDeathLarge or VfxClipId.SkullSmokeLarge or VfxClipId.ExplosionVoidLarge or VfxClipId.SpellPoisonLarge or VfxClipId.PoisonGasBurst or VfxClipId.PoisonGasRing or VfxClipId.AcidPool or VfxClipId.SplatterAcidLarge => "combat_skill_shadow",
        VfxClipId.SpellDefenseLarge => "combat_skill_guard",
        VfxClipId.SpellHealSmall or VfxClipId.SpellHealLarge or VfxClipId.SpellHasteLarge or VfxClipId.SparkleBurstSmall or VfxClipId.BubbleBurstLarge or VfxClipId.IceSphereBurst or VfxClipId.TidalFrostDome => "combat_skill_nature",
        VfxClipId.None or VfxClipId.ImpactBlueSmall or VfxClipId.ImpactBlueLarge or VfxClipId.ImpactGoldLarge or VfxClipId.ImpactVioletLarge or VfxClipId.ImpactHeavyLarge or VfxClipId.ImpactWhiteSmall or VfxClipId.ImpactYellowLarge or VfxClipId.StunnedStars or _ => null,
    };

    /// <summary>Harvest cue for a prop hit: ore clinks, trees thunk, bushes and grass rustle.</summary>
    public static string HarvestCue(PropCategory category, MapPropType prop) => category switch
    {
        PropCategory.Mineral => AudioCueIds.HarvestMine,
        PropCategory.Structure => AudioCueIds.HarvestChop,
        PropCategory.None or PropCategory.Flora or _ => prop switch
        {
            MapPropType.Bush or MapPropType.MushroomCluster or MapPropType.DryBush or MapPropType.DuneGrass or MapPropType.FallenBranch or MapPropType.Cactus => AudioCueIds.HarvestPick,
            MapPropType.None or MapPropType.OakTree or MapPropType.PineTree or MapPropType.SnowPine or MapPropType.PalmTree or MapPropType.BirchTree or MapPropType.WillowTree or MapPropType.DeadTree or MapPropType.CopperVein or MapPropType.IronVein or MapPropType.GoldVein or MapPropType.CoalDeposit or MapPropType.SilverVein or MapPropType.CrystalCluster or MapPropType.Boulder or MapPropType.BasaltPillar or MapPropType.AncientShrine or MapPropType.AcaciaTree or MapPropType.CherryBlossomTree or MapPropType.GlacialCrystal or MapPropType.LooseStones or MapPropType.EmberiteVein or MapPropType.StarfallVein or _ => AudioCueIds.HarvestChop,
        },
    };

    /// <summary>Ambience bed for a biome by day or night.</summary>
    public static string AmbienceCue(BiomeType biome, bool night) => biome switch
    {
        BiomeType.LushPlains or BiomeType.Savanna => night ? "amb_plains_night" : "amb_plains_day",
        BiomeType.AncientForest or BiomeType.BlossomWoods => night ? "amb_forest_night" : "amb_forest_day",
        BiomeType.TropicalJungle => "amb_jungle",
        BiomeType.MistySwamp => "amb_swamp",
        BiomeType.DuneDesert or BiomeType.RedMesa => "amb_desert",
        BiomeType.BeachSand or BiomeType.ShallowWater or BiomeType.DeepOcean => "amb_beach",
        BiomeType.FrozenTundra or BiomeType.AlpinePeaks => "amb_snow",
        BiomeType.VolcanicAshland => "amb_volcanic",
        BiomeType.SkyAbyss => "amb_sky",
        _ => night ? "amb_plains_night" : "amb_plains_day",
    };

    /// <summary>Exploration music: Skyhaven town theme, dungeon theme, or the overworld set of the biome group.</summary>
    public static string ExplorationMusic(WorldKind kind, BiomeType biome, bool night)
    {
        if (kind == WorldKind.TownHub)
        {
            return AudioCueIds.MusicTown;
        }

        if (kind == WorldKind.Dungeon)
        {
            return AudioCueIds.MusicDungeon;
        }

        return biome switch
        {
            BiomeType.DuneDesert or BiomeType.RedMesa or BiomeType.BeachSand => night ? "music_arid_night" : "music_arid_day",
            BiomeType.FrozenTundra or BiomeType.AlpinePeaks => night ? "music_cold_night" : "music_cold_day",
            BiomeType.VolcanicAshland or BiomeType.SkyAbyss => "music_volcanic",
            BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.LushPlains or BiomeType.AncientForest or BiomeType.MistySwamp or BiomeType.TropicalJungle or BiomeType.Savanna or BiomeType.BlossomWoods or _ => night ? "music_temperate_night" : "music_temperate_day",
        };
    }
}
