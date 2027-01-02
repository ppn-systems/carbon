// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

using Carbon.ScreenshotTool.Sheets.Animation;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>Every sheet of the showcase, in drawing order. A new sheet is its own file and one line here.</summary>
internal static class SheetList
{
    public static IReadOnlyList<IShowcaseSheet> All { get; } =
    [
        new MonsterShowcaseSheet(),
        new WaterCreatureSheet(),
        new Round4MonsterSheet(),
        new ItemCatalogueSheet(),
        new NewCatchSheet(),
        new DeepGoodsSheet(),
        new AttackPhaseSheet(AttackLineups.Monsters, "MONSTER ATTACKS BY WAY", "monsters_attack_phases"),
        new AttackPhaseSheet(AttackLineups.Bosses, "BOSS ATTACKS BY WAY", "boss_attack_phases"),
        new AttackPhaseSheet(AttackLineups.Monsters, "MONSTER ATTACKS BY WAY, IN INK", "monsters_attack_ink", ink: true),
        new AttackPhaseSheet(AttackLineups.Bosses, "BOSS ATTACKS BY WAY, IN INK", "boss_attack_ink", ink: true),
        new BossPageSheet(BossLineups.Lair, "WORLD BOSSES - ANIMATION, VFX & ENRAGE", "bosses_showcase.bmp"),
        new BossPageSheet(BossLineups.Phased, "PHASED BOSSES - ANIMATION, VFX & ENRAGE", "bosses_showcase_2.bmp"),
        new BossPageSheet(BossLineups.CoreLand, "LAND LAIR BOSSES - ANIMATION, VFX & ENRAGE", "bosses_showcase_3.bmp"),
        new ArrivalFilmSheet(),
        new DayNightEliteSheet(),
        new ActFilmstrip(),
        new HeroAttackFilmstrip(),
        new HeroImpactFilmstrip(),
        new ActorsLootFilmstrip(),
        new FireWeatherSheet(),
        new UndergroundSheet(),
        new ArrivalSecondSheet(),
        new CaveDwellersSheet(),
        new UnderworldBeastsSheet(),
        new LavaBeastsSheet(),
        new GloamStalkerSheet(),
        new ArenaFilmstrip(),
        new FlightSheet(),
        new DeepClimbSheet(),
        new MountsFilmstrip(),
        new BoatsFilmstrip(),
        new FishingFilmstrip(),
        new HeroBodySheet(),
        new VillagerSheet(),
        new PetSheet(),
        new StallSheet(),
        new HurtSheet(),
        DeathSheet.Styles(),
        DeathSheet.Black(),
        DeathSheet.Boss(),
        new PropFallSheet(),
        new JumpSheet(),
        new TransitionSheet(),
        new LocomotionSheet(),
        new BodyWeightSheet(),
        new WaitingSheet(),
        new MoodSheet(),
        new WalkCycleSheet(),
        new SecondaryMotionSheet(),
        new CropSheet(),
        new HeroStylesSheet(),
        new HeroArmourSheet(),
        new ItemLookSheet(),
        new ItemDropSheet(),
        new GearIconSheet(),
        new ItemCellSheet(),
        new GemSheet(),
        new HeldGearSheet(),
        new ShotSheet(),
        new SignSheet(),
        new PlacesSheet(),
        new GreatRockSheet(),
        new CrackedWallSheet(),
        new FlightCloudSheet(),
    ];
}
