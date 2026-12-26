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
        new AttackPhaseSheet(AttackLineups.Monsters, new AttackTimeline(68f, 58f), "MONSTER ATTACK PHASE TIMELINES", "monsters_attack_phases.bmp"),
        new AttackPhaseSheet(AttackLineups.Bosses, new AttackTimeline(52f, 42f), "WORLD BOSS ATTACK PATTERNS, TELEGRAPHS AND IMPACT VFX",
            "boss_attack_phases.bmp"),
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
        new ArenaFilmstrip(),
        new FlightSheet(),
        new MountsFilmstrip(),
        new BoatsFilmstrip(),
        new FishingFilmstrip(),
        new HeroBodySheet(),
        new VillagerSheet(),
        new PetSheet(),
        new StallSheet(),
        new HurtSheet(),
        DeathSheet.Styles(),
        DeathSheet.Boss(),
        new PropFallSheet(),
        new JumpSheet(),
        new TransitionSheet(),
        new LocomotionSheet(),
        new WalkCycleSheet(),
        new SecondaryMotionSheet(),
        new CropSheet(),
        new HeroStylesSheet(),
        new HeroArmourSheet(),
        new ItemLookSheet(),
        new ItemDropSheet(),
        new GearIconSheet(),
        new ItemCellSheet(),
        new HeldGearSheet(),
    ];
}
