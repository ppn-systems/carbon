// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Compilation;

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
        new AttackPhaseSheet(AttackLineups.Bosses, new AttackTimeline(52f, 42f), "WORLD BOSS ATTACK PATTERNS, TELEGRAPHS AND IMPACT VFX", "boss_attack_phases.bmp"),
        new InlineSheet(s => BossShowcaseSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Vfx, s.Screen, Path.Combine(s.OutputDir, "bosses_showcase.bmp"))),
        new InlineSheet(s => BossShowcaseSheet.RenderRound4(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Vfx, s.Screen, Path.Combine(s.OutputDir, "bosses_showcase_2.bmp"))),
        new InlineSheet(s => BossShowcaseSheet.RenderCoreLandBosses(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Vfx, s.Screen, Path.Combine(s.OutputDir, "bosses_showcase_3.bmp"))),
        new InlineSheet(s => ArrivalFilmSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new DayNightEliteSheet(),
        new InlineSheet(s => ActFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => HeroAttackFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, Path.Combine(s.OutputDir, "hero_attacks.bmp"))),
        new InlineSheet(s => HeroImpactFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, Path.Combine(s.OutputDir, "hero_impact.bmp"))),
        new InlineSheet(s => ActorsLootFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, Path.Combine(s.OutputDir, "actors_loot.bmp"))),
        new InlineSheet(s => FireWeatherSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Screen, Path.Combine(s.OutputDir, "fire_weather.bmp"))),
        new InlineSheet(s => ArenaFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Screen, s.OutputDir)),
        new InlineSheet(s => FlightSheet.Render(s.Window, s.Geometry, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => MountsFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, VectorArtValidator.TryFindArtRootDirectory()!, s.Screen, s.OutputDir)),
        new InlineSheet(s => BoatsFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, VectorArtValidator.TryFindArtRootDirectory()!, s.Screen, s.OutputDir)),
        new InlineSheet(s => FishingFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => HeroBodySheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, Path.Combine(s.OutputDir, "hero_bodies.bmp"))),
        new InlineSheet(s => VillagerSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => PetSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => StallSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => AnimationStateFilmstrip.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => CropSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, s.OutputDir)),
        new InlineSheet(s => HeroStyleSheet.Render(s.Window, s.Geometry, s.Sprites, s.Font, s.Art, s.Screen, Path.Combine(s.OutputDir, "hero_styles.bmp"), Path.Combine(s.OutputDir, "hero_armour.bmp"))),
        new GearIconSheet(),
        new ItemCellSheet(),
        new HeldGearSheet(),
    ];
}
