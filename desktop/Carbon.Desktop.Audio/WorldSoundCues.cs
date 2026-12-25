// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Audio;

/// <summary>Pure game-state → cue id tables (ADR-057). Returning <see langword="null"/> means "no sound".</summary>
internal static class WorldSoundCues
{

    /// <summary>Footstep cue for the surface under the hero: a floor tile wins over the biome.</summary>
    public static string StepCue(BiomeKind biome, StructureKind floor, SwimState swim)
    {
        if (swim != SwimState.Walking)
        {
            return "step_water";
        }

        if (floor is StructureKind.WoodFloor or StructureKind.PlankDeck or StructureKind.WoodBridge)
        {
            return "step_wood";
        }

        if (floor == StructureKind.StoneFloor)
        {
            return "step_stone";
        }

        return biome switch
        {
            BiomeKind.BeachSand or BiomeKind.DuneDesert or BiomeKind.RedMesa => "step_sand",
            BiomeKind.FrozenTundra => "step_snow",
            BiomeKind.AlpinePeaks or BiomeKind.VolcanicAshland or BiomeKind.SkyAbyss or BiomeKind.Cavern => "step_stone",
            BiomeKind.ShallowWater or BiomeKind.DeepOcean or BiomeKind.MistySwamp => "step_water",
            BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.Savanna or BiomeKind.BlossomWoods or _ => "step_grass",
        };
    }

    /// <summary>Cue for the start of a local action (swing per weapon, skill cast per element, meal or drink, build).</summary>
    public static string? ActionCue(ActionAnimationKind kind, ConsumedSound consumed, bool onTile) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash => "combat_swing_sword",
        ActionAnimationKind.AxeChop => "combat_swing_axe",
        ActionAnimationKind.PickaxeMine => "combat_swing_pickaxe",
        ActionAnimationKind.Punch => "combat_swing_punch",
        ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot => "combat_bow_shot",
        ActionAnimationKind.StaffCast => "combat_staff_cast",
        ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink => ConsumeCue(consumed),
        // A repair or a forge of what is carried has its own sound.
        ActionAnimationKind.Hammer => onTile ? AudioCueIds.BuildPlace : null,
        ActionAnimationKind.FlameBurst => "combat_skill_fire",
        ActionAnimationKind.LightningStrike => "combat_skill_lightning",
        ActionAnimationKind.ArcaneWave => "combat_skill_arcane",
        ActionAnimationKind.EarthSlam => "combat_skill_earth",
        ActionAnimationKind.ShadowDash => "combat_skill_shadow",
        ActionAnimationKind.GuardAegis => "combat_skill_guard",
        ActionAnimationKind.SelfAura => "combat_skill_nature",
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.MonsterBowShot or ActionAnimationKind.MonsterSpellCast or ActionAnimationKind.MonsterHeavySlam or ActionAnimationKind.Reach or ActionAnimationKind.Fell or ActionAnimationKind.Till or
        ActionAnimationKind.Sow or ActionAnimationKind.Pour or ActionAnimationKind.Pluck or ActionAnimationKind.Dig or ActionAnimationKind.Kneel or _ => null,
    };

    private static string? ConsumeCue(ConsumedSound consumed)
    {
        if (consumed == ConsumedSound.Drink)
        {
            return AudioCueIds.Drink;
        }

        return consumed == ConsumedSound.Meal ? AudioCueIds.Eat : null;
    }

    /// <summary>
    /// Cue for another player's weapon swing, placed in the world. Its ids are not the hero's, so that others never use up
    /// the hero's cooldown or instances.
    /// </summary>
    public static string? OtherSwingCue(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash => "combat_swing_sword_other",
        ActionAnimationKind.AxeChop => "combat_swing_axe_other",
        ActionAnimationKind.PickaxeMine => "combat_swing_pickaxe_other",
        ActionAnimationKind.Punch => "combat_swing_punch_other",
        ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot => "combat_bow_shot_other",
        ActionAnimationKind.StaffCast => "combat_staff_cast_other",
        ActionAnimationKind.Hammer => "build_place_other",
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink or ActionAnimationKind.Reach or ActionAnimationKind.Fell or
        ActionAnimationKind.Till or ActionAnimationKind.Sow or ActionAnimationKind.Pour or ActionAnimationKind.Pluck or
        ActionAnimationKind.Dig or ActionAnimationKind.Kneel or ActionAnimationKind.ArcaneWave or ActionAnimationKind.SelfAura or
        ActionAnimationKind.MonsterBowShot or ActionAnimationKind.MonsterSpellCast or ActionAnimationKind.MonsterHeavySlam or
        ActionAnimationKind.EarthSlam or ActionAnimationKind.ShadowDash or ActionAnimationKind.FlameBurst or
        ActionAnimationKind.LightningStrike or ActionAnimationKind.GuardAegis or _ => null,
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

    /// <summary>
    /// Harvest cue for a prop hit: ore clinks, trees thunk, bushes and grass rustle; a wall of stone or metal sounds like
    /// rock and one of wood like wood.
    /// </summary>
    public static string HarvestCue(PropCategory category, MapPropKind prop, StructureMaterial material = StructureMaterial.Wood) => category switch
    {
        PropCategory.Mineral => AudioCueIds.HarvestMine,
        PropCategory.Structure => material == StructureMaterial.Wood ? AudioCueIds.HarvestChop : AudioCueIds.HarvestMine,
        PropCategory.None or PropCategory.Flora or _ => prop switch
        {
            MapPropKind.Bush or MapPropKind.MushroomCluster or MapPropKind.DryBush or MapPropKind.DuneGrass or MapPropKind.FallenBranch or MapPropKind.Cactus or MapPropKind.CobwebCluster => AudioCueIds.HarvestPick,
            MapPropKind.None or MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree or MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.GoldVein or MapPropKind.CoalDeposit or MapPropKind.SilverVein or MapPropKind.CrystalCluster or MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.AncientShrine or MapPropKind.AcaciaTree or MapPropKind.CherryBlossomTree or MapPropKind.GlacialCrystal or MapPropKind.LooseStones or MapPropKind.EmberiteVein or MapPropKind.StarfallVein or MapPropKind.BonePile or MapPropKind.SoulBrazier or MapPropKind.StalagmiteSpire or MapPropKind.FloorSpikeTrap or MapPropKind.ToxicSporeVent or _ => AudioCueIds.HarvestChop,
        },
    };

    /// <summary>Ambience bed for a biome by day or night.</summary>
    public static string AmbienceCue(BiomeKind biome, bool night) => biome switch
    {
        BiomeKind.LushPlains or BiomeKind.Savanna => night ? "amb_plains_night" : "amb_plains_day",
        BiomeKind.AncientForest or BiomeKind.BlossomWoods => night ? "amb_forest_night" : "amb_forest_day",
        BiomeKind.TropicalJungle => "amb_jungle",
        BiomeKind.MistySwamp => "amb_swamp",
        BiomeKind.DuneDesert or BiomeKind.RedMesa => "amb_desert",
        BiomeKind.BeachSand or BiomeKind.ShallowWater or BiomeKind.DeepOcean => "amb_beach",
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => "amb_snow",
        BiomeKind.VolcanicAshland or BiomeKind.Cavern => "amb_volcanic",
        BiomeKind.SkyAbyss => "amb_sky",
        _ => night ? "amb_plains_night" : "amb_plains_day",
    };

    /// <summary>Exploration music: Skyhaven town theme, dungeon theme, or the overworld set of the biome group.</summary>
    public static string ExplorationMusic(WorldKind kind, BiomeKind biome, bool night)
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
            BiomeKind.DuneDesert or BiomeKind.RedMesa or BiomeKind.BeachSand => night ? "music_arid_night" : "music_arid_day",
            BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => night ? "music_cold_night" : "music_cold_day",
            BiomeKind.VolcanicAshland or BiomeKind.SkyAbyss or BiomeKind.Cavern => "music_volcanic",
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.MistySwamp or BiomeKind.TropicalJungle or BiomeKind.Savanna or BiomeKind.BlossomWoods or _ => night ? "music_temperate_night" : "music_temperate_day",
        };
    }
}
