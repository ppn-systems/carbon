// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Audio.Tracking;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.App.Audio.Playback;

/// <summary>Pure game-state → cue id tables (ADR-057). Returning <see langword="null"/> means "no sound".</summary>
internal static class WorldSoundCues
{
    /// <summary>Footstep cue for the surface under the hero: a floor tile wins over the biome.</summary>
    public static string StepCue(BiomeKind biome, StructureKind floor, SwimState swim)
    {
        if (swim != SwimState.Walking)
        {
            return AudioCueIds.StepWater;
        }

        if (floor is StructureKind.WoodFloor or StructureKind.PlankDeck or StructureKind.WoodBridge)
        {
            return AudioCueIds.StepWood;
        }

        if (floor == StructureKind.StoneFloor)
        {
            return AudioCueIds.StepStone;
        }

        return biome switch
        {
            BiomeKind.BeachSand or BiomeKind.DuneDesert or BiomeKind.RedMesa or BiomeKind.SunlessShore => AudioCueIds.StepSand,
            // The crystal floor crunches as frozen ground does.
            BiomeKind.FrozenTundra or BiomeKind.CrystalForest => AudioCueIds.StepSnow,
            BiomeKind.AlpinePeaks or BiomeKind.VolcanicAshland or BiomeKind.SkyAbyss or BiomeKind.Cavern or BiomeKind.SeaOfFire => AudioCueIds.StepStone,
            BiomeKind.ShallowWater or BiomeKind.DeepOcean or BiomeKind.MistySwamp => AudioCueIds.StepWater,
            BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.Savanna or BiomeKind.BlossomWoods or BiomeKind.GlowcapForest or _ => AudioCueIds.StepGrass,
        };
    }

    /// <summary>Cue of another's step on the surface under them: the hero's files, placed in the world.</summary>
    public static string OtherStepCue(BiomeKind biome, StructureKind floor, SwimState swim) => StepCue(biome, floor, swim) switch
    {
        AudioCueIds.StepWater => AudioCueIds.OtherStepWater,
        AudioCueIds.StepWood => AudioCueIds.OtherStepWood,
        AudioCueIds.StepStone => AudioCueIds.OtherStepStone,
        AudioCueIds.StepSand => AudioCueIds.OtherStepSand,
        AudioCueIds.StepSnow => AudioCueIds.OtherStepSnow,
        _ => AudioCueIds.OtherStepGrass,
    };

    /// <summary>
    /// Cue of a local action: a swing per weapon or a skill cast per element as it starts, an act of the hands at its
    /// contact.
    /// </summary>
    public static string? ActionCue(ActionAnimationKind kind, ConsumedSound consumed, bool onTile) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash => AudioCueIds.SwingSword,
        ActionAnimationKind.AxeChop => AudioCueIds.SwingAxe,
        ActionAnimationKind.PickaxeMine => AudioCueIds.SwingPickaxe,
        ActionAnimationKind.Punch => AudioCueIds.SwingPunch,
        ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot => AudioCueIds.BowShot,
        ActionAnimationKind.StaffCast => AudioCueIds.StaffCast,
        ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink => ConsumeCue(consumed),
        // A repair or a forge of what is carried has its own sound.
        ActionAnimationKind.Hammer => onTile ? AudioCueIds.BuildPlace : null,
        ActionAnimationKind.FlameBurst => AudioCueIds.SkillFire,
        ActionAnimationKind.LightningStrike => AudioCueIds.SkillLightning,
        ActionAnimationKind.ArcaneWave => AudioCueIds.SkillArcane,
        ActionAnimationKind.EarthSlam => AudioCueIds.SkillEarth,
        ActionAnimationKind.ShadowDash => AudioCueIds.SkillShadow,
        ActionAnimationKind.GuardAegis => AudioCueIds.SkillGuard,
        ActionAnimationKind.SelfAura => AudioCueIds.SkillNature,
        ActionAnimationKind.Till => AudioCueIds.FarmTill,
        ActionAnimationKind.Sow => AudioCueIds.FarmSow,
        ActionAnimationKind.Pour => AudioCueIds.FarmPour,
        ActionAnimationKind.Dig => AudioCueIds.DigSpade,
        // What is picked up off the ground is heard when it arrives in the bag.
        ActionAnimationKind.Pluck => onTile ? AudioCueIds.HarvestPick : null,
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.Reach or ActionAnimationKind.Fell or
        ActionAnimationKind.Kneel or _ => null,
    };

    private static string? ConsumeCue(ConsumedSound consumed)
    {
        if (consumed == ConsumedSound.Drink)
        {
            return AudioCueIds.Drink;
        }

        if (consumed == ConsumedSound.Horn)
        {
            return AudioCueIds.BossHorn;
        }

        return consumed == ConsumedSound.Meal ? AudioCueIds.Eat : null;
    }

    /// <summary>
    /// Cue for another player's weapon swing or act, placed in the world. Its ids are not the hero's, so that others never
    /// use up the hero's cooldown or instances. Another's meal is not heard.
    /// </summary>
    public static string? OtherHandCue(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SwordSlash or ActionAnimationKind.SpinSlash => AudioCueIds.OtherSwingSword,
        ActionAnimationKind.AxeChop => AudioCueIds.OtherSwingAxe,
        ActionAnimationKind.PickaxeMine => AudioCueIds.OtherSwingPickaxe,
        ActionAnimationKind.Punch => AudioCueIds.OtherSwingPunch,
        ActionAnimationKind.BowShot or ActionAnimationKind.VolleyShot => AudioCueIds.OtherBowShot,
        ActionAnimationKind.StaffCast => AudioCueIds.OtherStaffCast,
        ActionAnimationKind.Hammer => AudioCueIds.OtherBuildPlace,
        ActionAnimationKind.Till => AudioCueIds.OtherFarmTill,
        ActionAnimationKind.Sow => AudioCueIds.OtherFarmSow,
        ActionAnimationKind.Pour => AudioCueIds.OtherFarmPour,
        ActionAnimationKind.Dig => AudioCueIds.OtherDigSpade,
        ActionAnimationKind.Pluck => AudioCueIds.OtherHarvestPick,
        ActionAnimationKind.None or ActionAnimationKind.MonsterStrike or ActionAnimationKind.ConsumeItem or ActionAnimationKind.Drink or ActionAnimationKind.Reach or ActionAnimationKind.Fell or
        ActionAnimationKind.Kneel or ActionAnimationKind.ArcaneWave or ActionAnimationKind.SelfAura or
        ActionAnimationKind.EarthSlam or ActionAnimationKind.ShadowDash or ActionAnimationKind.FlameBurst or
        ActionAnimationKind.LightningStrike or ActionAnimationKind.GuardAegis or _ => null,
    };

    /// <summary>
    /// Cue for another player's skill, placed in the world: the element the hero's own cast has. A skill done with a weapon
    /// is heard as that weapon (<see cref="OtherHandCue"/>).
    /// </summary>
    public static string? OtherCastCue(ActionAnimationKind kind) => kind is
        ActionAnimationKind.FlameBurst or ActionAnimationKind.LightningStrike or ActionAnimationKind.ArcaneWave or
        ActionAnimationKind.EarthSlam or ActionAnimationKind.ShadowDash or ActionAnimationKind.GuardAegis or ActionAnimationKind.SelfAura
        ? ActionCue(kind, ConsumedSound.Silent, onTile: false)
        : null;

    /// <summary>Cue for a spawned VFX: telegraphs, and bursts by element. Plain impacts are silent.</summary>
    public static string? VfxCue(VfxClipId clip) => clip switch
    {
        VfxClipId.SymbolWarningSmall or VfxClipId.ChargeUpSmall => AudioCueIds.BossTelegraph,
        VfxClipId.ExplosionFlameSmall or VfxClipId.FireBurnSmall or VfxClipId.FireInfernoLarge or VfxClipId.InfernoCataclysm or VfxClipId.FireColumnPillar => AudioCueIds.SkillFire,
        VfxClipId.LightningBurstSmall or VfxClipId.LightningBurstLarge or VfxClipId.LightningStrikeLarge or VfxClipId.LightningAuraLarge or VfxClipId.SkyLightningBolt or VfxClipId.BlueLightningArc or VfxClipId.TwoColorStorm => AudioCueIds.SkillLightning,
        VfxClipId.WarpDashLarge or VfxClipId.ExplosionNovaLarge or VfxClipId.LightBurstLarge or VfxClipId.SpellAttackLarge => AudioCueIds.SkillArcane,
        VfxClipId.SmokeSlamLarge or VfxClipId.ShockwaveCircle or VfxClipId.ExplosionShockLarge or VfxClipId.ExplosionEpicLarge => AudioCueIds.SkillEarth,
        VfxClipId.SpellDeathLarge or VfxClipId.SkullSmokeLarge or VfxClipId.ExplosionVoidLarge or VfxClipId.SpellPoisonLarge or VfxClipId.PoisonGasBurst or VfxClipId.PoisonGasRing or VfxClipId.AcidPool or VfxClipId.SplatterAcidLarge => AudioCueIds.SkillShadow,
        VfxClipId.SpellDefenseLarge => AudioCueIds.SkillGuard,
        VfxClipId.SpellHealSmall or VfxClipId.SpellHealLarge or VfxClipId.SpellHasteLarge or VfxClipId.SparkleBurstSmall or VfxClipId.BubbleBurstLarge or VfxClipId.IceSphereBurst or VfxClipId.TidalFrostDome => AudioCueIds.SkillNature,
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
            MapPropKind.Bush or MapPropKind.MushroomCluster or MapPropKind.DryBush or MapPropKind.DuneGrass or MapPropKind.FallenBranch or MapPropKind.Cactus or MapPropKind.CobwebCluster or MapPropKind.GlowcapBed => AudioCueIds.HarvestPick,
            MapPropKind.None or MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree or MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.GoldVein or MapPropKind.CoalDeposit or MapPropKind.SilverVein or MapPropKind.CrystalCluster or MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.AncientShrine or MapPropKind.AcaciaTree or MapPropKind.CherryBlossomTree or MapPropKind.GlacialCrystal or MapPropKind.LooseStones or MapPropKind.EmberiteVein or MapPropKind.StarfallVein or MapPropKind.BonePile or MapPropKind.SoulBrazier or MapPropKind.StalagmiteSpire or MapPropKind.FloorSpikeTrap or MapPropKind.ToxicSporeVent or MapPropKind.Motherlode
                or MapPropKind.IcicleCluster or MapPropKind.FrozenBones or MapPropKind.BuriedPillar or MapPropKind.SandDrift or MapPropKind.CaveRoots or MapPropKind.GlowCaps
                or MapPropKind.EmberCrack or MapPropKind.BasaltShards or MapPropKind.FrostRimeTrap or MapPropKind.SandBladeTrap or MapPropKind.EmberVent or
                MapPropKind.GiantGlowcap or MapPropKind.MossyBoulder or MapPropKind.SporePods or MapPropKind.DripstoneCluster or
                MapPropKind.DrownedPillar or MapPropKind.LightReeds or MapPropKind.WaveWornRock or MapPropKind.ShellHeap or MapPropKind.PearlClam or
                MapPropKind.CrystalSpire or MapPropKind.CrystalFan or MapPropKind.GeodeBoulder or MapPropKind.SingingShards or MapPropKind.ResonantVein or
                MapPropKind.CinderChimney or MapPropKind.ObsidianBlades or MapPropKind.CooledFlow or MapPropKind.EmberGeode or MapPropKind.SlagheartVein or MapPropKind.GreatRock or MapPropKind.CrackedWall or _ => AudioCueIds.HarvestChop,
        },
    };

    /// <summary>Ambience bed for a biome by day or night.</summary>
    public static string AmbienceCue(BiomeKind biome, bool night) => biome switch
    {
        BiomeKind.LushPlains or BiomeKind.Savanna => night ? AudioCueIds.AmbiencePlainsNight : AudioCueIds.AmbiencePlainsDay,
        BiomeKind.AncientForest or BiomeKind.BlossomWoods => night ? AudioCueIds.AmbienceForestNight : AudioCueIds.AmbienceForestDay,
        BiomeKind.TropicalJungle => AudioCueIds.AmbienceJungle,
        BiomeKind.MistySwamp => AudioCueIds.AmbienceSwamp,
        BiomeKind.DuneDesert or BiomeKind.RedMesa => AudioCueIds.AmbienceDesert,
        BiomeKind.BeachSand or BiomeKind.ShallowWater or BiomeKind.DeepOcean => AudioCueIds.AmbienceBeach,
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => AudioCueIds.AmbienceSnow,
        BiomeKind.VolcanicAshland => AudioCueIds.AmbienceVolcanic,
        BiomeKind.Cavern => AudioCueIds.AmbienceCave,
        BiomeKind.GlowcapForest => AudioCueIds.AmbienceGlowcap,
        BiomeKind.SunlessShore => AudioCueIds.AmbienceSunless,
        BiomeKind.CrystalForest => AudioCueIds.AmbienceCrystal,
        BiomeKind.SeaOfFire => AudioCueIds.AmbienceFireSea,
        BiomeKind.SkyAbyss => AudioCueIds.AmbienceSky,
        _ => night ? AudioCueIds.AmbiencePlainsNight : AudioCueIds.AmbiencePlainsDay,
    };

    /// <summary>The cue of a sign that is heard; <see langword="null"/> for one that makes no sound.</summary>
    public static string? SignCue(SignKind kind) => kind switch
    {
        SignKind.Steps => AudioCueIds.DreadSteps,
        SignKind.Stone => AudioCueIds.DreadStone,
        SignKind.Drag => AudioCueIds.DreadDrag,
        SignKind.Breath => AudioCueIds.DreadBreath,
        SignKind.Knock => AudioCueIds.DreadKnock,
        SignKind.Whisper => AudioCueIds.DreadWhisper,
        SignKind.Groan => AudioCueIds.DreadGroan,
        SignKind.Shape => AudioCueIds.DreadPass,
        SignKind.LanternSinks => AudioCueIds.DreadGutter,
        SignKind.GlowcapsDark => AudioCueIds.DreadWilt,
        SignKind.Ripple => AudioCueIds.DreadDrip,
        SignKind.LateReflection => AudioCueIds.DreadChime,
        SignKind.None or SignKind.Hush or SignKind.Eyes or _ => null,
    };

    /// <summary>
    /// Exploration music: Skyhaven town theme, the underworld's piece, dungeon theme, or the overworld set of the biome
    /// group. An arena has the dungeons' theme, whatever its kind.
    /// </summary>
    public static string ExplorationMusic(WorldKind kind, bool arena, BiomeKind biome, bool night)
    {
        if (arena)
        {
            return AudioCueIds.MusicDungeon;
        }

        if (kind == WorldKind.TownHub)
        {
            return AudioCueIds.MusicTown;
        }

        // The underworld is a dungeon to the server; its regions tell it apart.
        if (BiomeLand.IsUnderworld(biome))
        {
            return AudioCueIds.MusicUnderworld;
        }

        if (kind == WorldKind.Dungeon)
        {
            return AudioCueIds.MusicDungeon;
        }

        return biome switch
        {
            BiomeKind.DuneDesert or BiomeKind.RedMesa or BiomeKind.BeachSand => night ? AudioCueIds.MusicAridNight : AudioCueIds.MusicAridDay,
            BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => night ? AudioCueIds.MusicColdNight : AudioCueIds.MusicColdDay,
            BiomeKind.VolcanicAshland or BiomeKind.SkyAbyss or BiomeKind.Cavern or BiomeKind.GlowcapForest or BiomeKind.SunlessShore or
                BiomeKind.CrystalForest or BiomeKind.SeaOfFire => AudioCueIds.MusicVolcanic,
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.MistySwamp or BiomeKind.TropicalJungle or BiomeKind.Savanna or BiomeKind.BlossomWoods or _ => night ? AudioCueIds.MusicTemperateNight : AudioCueIds.MusicTemperateDay,
        };
    }

    /// <summary>Cue of a landing: on the feet, or into water.</summary>
    public static string LandingCue(SwimState swim) => swim == SwimState.Walking ? AudioCueIds.Land : AudioCueIds.Splash;

    /// <summary>Cue of a door that moved.</summary>
    public static string DoorCue(bool opened) => opened ? AudioCueIds.DoorOpen : AudioCueIds.DoorClose;

    /// <summary>Cue of a journey: by airship, or through a portal.</summary>
    public static string TravelCue(bool airship) => airship ? AudioCueIds.Airship : AudioCueIds.Portal;

    /// <summary>Cue of gold that changed hands at the trader's.</summary>
    public static string TradeCue(bool spent) => spent ? AudioCueIds.TradeBuy : AudioCueIds.TradeSell;

    /// <summary>Cue of an enchant roll's result.</summary>
    public static string EnchantCue(bool succeeded) => succeeded ? AudioCueIds.EnchantSuccess : AudioCueIds.EnchantFail;

    /// <summary>Cue of a repair's answer.</summary>
    public static string RepairCue(bool succeeded) => succeeded ? AudioCueIds.Repair : AudioCueIds.UiError;

    /// <summary>Cue of the Lucky Wheel coming to rest (ADR-082).</summary>
    public static string WheelCue(bool jackpot) => jackpot ? AudioCueIds.ForgeSuccess : AudioCueIds.EnchantSuccess;

    /// <summary>Cue of a forge animation beat.</summary>
    public static string ForgeCue(ForgeSfxCue cue) => cue switch
    {
        ForgeSfxCue.ChargeStart => AudioCueIds.ForgeCharge,
        ForgeSfxCue.HammerStrike => AudioCueIds.ForgeHammer,
        ForgeSfxCue.SuccessChime => AudioCueIds.ForgeSuccess,
        ForgeSfxCue.DullClank => AudioCueIds.ForgeNoChange,
        ForgeSfxCue.Crack => AudioCueIds.ForgeCrack,
        ForgeSfxCue.Shatter or _ => AudioCueIds.ForgeShatter,
    };

    /// <summary>Cue of a player-to-player trade moment (ADR-059): request, button, swap, or an end without one.</summary>
    public static string PlayerTradeCue(PlayerTradeSfxCue cue) => cue switch
    {
        PlayerTradeSfxCue.Invite => AudioCueIds.UiNotify,
        PlayerTradeSfxCue.Button => AudioCueIds.UiClick,
        PlayerTradeSfxCue.Completed => AudioCueIds.TradeSell,
        PlayerTradeSfxCue.Ended or _ => AudioCueIds.UiError,
    };

    /// <summary>Cue of a strike's thunder: near it cracks, far off it rolls.</summary>
    public static string ThunderCue(bool near) => near ? AudioCueIds.ThunderCrack : AudioCueIds.ThunderRoll;

    /// <summary>Cue of a boss at a turning point: in a rage, or not.</summary>
    public static string BossCue(bool rage) => rage ? AudioCueIds.BossEnrage : AudioCueIds.BossRoar;

    /// <summary>Cue of a window that changed: one opened, or the last one closed.</summary>
    public static string WindowCue(bool open) => open ? AudioCueIds.UiOpen : AudioCueIds.UiClose;
}
