// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Actors;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Headless-friendly windowed visual showcase generator (<c>--showcase &lt;outputDir&gt;</c>)
/// that renders upgraded <c>.cvg.json</c> monster rigs, attack animations, VFX trails,
/// items, and structures to BMP files for automated visual inspection.
/// </summary>
internal static class ArtShowcaseRunner
{
    // ADR-032 D14 water creatures, from the shore to the abyss: (archetype, attack clip, name, habitat).
    private static readonly (ushort ArchetypeId, string AttackClip, string Name, string Habitat)[] s_waterLineup =
    [
        (WorldActorCatalog.ShoreCrab, "attack", "Shore Crab", "Shore - Medium"),
        (WorldActorCatalog.PiranhaSlime, "attack_leap", "Piranha Slime", "Shallow - Deep"),
        (WorldActorCatalog.DriftJelly, "attack_spell", "Drift Jelly", "Medium - Deep"),
        (WorldActorCatalog.AbyssEel, "attack_leap", "Abyss Eel", "Deep - Abyss"),
        (WorldActorCatalog.AbyssLeviathan, "attack_spell", "Abyss Leviathan", "Boss - Abyss lair"),
    ];

    private static readonly (ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind)[] s_monsterLineup =
    [
        (WorldActorCatalog.WildSlime, "attack_leap", ActionAnimationKind.MonsterStrike),
        (WorldActorCatalog.FrostWolf, "attack_leap", ActionAnimationKind.MonsterStrike),
        (WorldActorCatalog.SkeletonArcher, "attack_bow", ActionAnimationKind.MonsterBowShot),
        (WorldActorCatalog.RockGolem, "attack_slam", ActionAnimationKind.MonsterHeavySlam),
        (WorldActorCatalog.AshWraith, "attack_spell", ActionAnimationKind.MonsterSpellCast),
        (WorldActorCatalog.OrcShaman, "attack_cast", ActionAnimationKind.MonsterSpellCast),
        (WorldActorCatalog.CrimsonDemon, "attack_slam", ActionAnimationKind.MonsterHeavySlam),
    ];

    // Prompt #12 biome signature monsters (archetypes 118-125 are data-only, so names and drops are listed here).
    private static readonly (ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop)[] s_biomeLineup =
    [
        (118, "attack_leap", ActionAnimationKind.MonsterStrike, "Thornback Boar", "Boar Hide"),
        (119, "attack_spell", ActionAnimationKind.MonsterHeavySlam, "Moss Warden", "Heartwood"),
        (120, "attack_leap", ActionAnimationKind.MonsterStrike, "Bog Lurker", "Lurker Hide"),
        (121, "attack_cast", ActionAnimationKind.MonsterSpellCast, "Dune Scorpion", "Chitin Plate"),
        (122, "attack_leap", ActionAnimationKind.MonsterStrike, "Shade Panther", "Shade Pelt"),
        (123, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Bloom Moth", "Moth Dust"),
        (124, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Cinder Salamander", "Salamander Scale"),
        (125, "attack_cast", ActionAnimationKind.MonsterBowShot, "Storm Harpy", "Storm Feather"),
    ];

    // Round 4 monsters (archetypes 129-137, data-only), split over two bands of one page.
    private static readonly (ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop)[] s_round4LineupA =
    [
        (129, "attack_leap", ActionAnimationKind.MonsterStrike, "Tide Reaver", "Reaver Shell"),
        (130, "attack", ActionAnimationKind.MonsterStrike, "Sand Crawler", "Slime Gel"),
        (131, "attack_leap", ActionAnimationKind.MonsterStrike, "Stalker Hound", "Hound Fang"),
        (132, "attack_leap", ActionAnimationKind.MonsterHeavySlam, "Gnoll Raider", "Gnoll Hide"),
        (133, "attack_cast", ActionAnimationKind.MonsterBowShot, "Gnoll Trapper", "Gnoll Hide"),
    ];

    private static readonly (ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop)[] s_round4LineupB =
    [
        (134, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Dust Djinn", "Djinn Ember"),
        (135, "attack_leap", ActionAnimationKind.MonsterStrike, "Sand Wyrm", "Wyrm Scale"),
        (136, "attack_spell", ActionAnimationKind.MonsterHeavySlam, "Tundra Yeti", "Yeti Fur"),
        (137, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Reef Siren", "Siren Scale"),
        (WorldActorCatalog.DeathKnight, "attack_spell", ActionAnimationKind.MonsterSpellCast, "Death Knight", "Bone Shard"),
    ];

    // (archetype, attack kind, shape, area radius, half-angle degrees, label): one filmstrip row per monster attack.
    private static readonly (ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, string Label)[] s_attackLineup =
    [
        (WorldActorCatalog.WildSlime, AttackKind.Leap, AttackAreaShape.Circle, 26f, 0f, "Wild Slime - Leap"),
        (WorldActorCatalog.WildSlime, AttackKind.Melee, AttackAreaShape.Cone, 22f, 50f, "Wild Slime - Bite"),
        (WorldActorCatalog.FrostWolf, AttackKind.Leap, AttackAreaShape.Circle, 22f, 0f, "Frost Wolf - Pounce"),
        (WorldActorCatalog.SkeletonArcher, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Skeleton - Bow Shot"),
        (WorldActorCatalog.RockGolem, AttackKind.Melee, AttackAreaShape.Cone, 34f, 80f, "Rock Golem - Slam"),
        (WorldActorCatalog.AshWraith, AttackKind.Spell, AttackAreaShape.Circle, 40f, 0f, "Ash Wraith - Eruption"),
        (WorldActorCatalog.OrcShaman, AttackKind.Spell, AttackAreaShape.Cone, 60f, 30f, "Orc Shaman - Hex Cone"),
        (WorldActorCatalog.OrcShaman, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Orc Shaman - Bolt"),
        (WorldActorCatalog.CrimsonDemon, AttackKind.Leap, AttackAreaShape.Circle, 36f, 0f, "Crimson Demon - Leap"),
    ];

    // Prompt #14 land world bosses (archetypes 126-128 are data-only, like the biome signature monsters).
    internal const ushort ElderRootwarden = 126;
    internal const ushort MireMatriarch = 127;
    internal const ushort TempestRoc = 128;

    // Every world boss attack with its telegraph and the impact VFX its monsters.json visualVfxId plays on Active.
    private static readonly (ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, string Label)[] s_bossAttackLineup =
    [
        (ElderRootwarden, AttackKind.Spell, AttackAreaShape.Circle, 86f, 0f, "Rootwarden - Root Eruption"),
        (ElderRootwarden, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Rootwarden - Thorn Volley"),
        (ElderRootwarden, AttackKind.Leap, AttackAreaShape.Circle, 56f, 0f, "Rootwarden - Stomp"),
        (ElderRootwarden, AttackKind.Melee, AttackAreaShape.Cone, 62f, 120f, "Rootwarden - Bough Sweep"),
        (MireMatriarch, AttackKind.Spell, AttackAreaShape.Circle, 90f, 0f, "Matriarch - Bile Geyser"),
        (MireMatriarch, AttackKind.Spell, AttackAreaShape.Cone, 140f, 34f, "Matriarch - Toxic Breath"),
        (MireMatriarch, AttackKind.Leap, AttackAreaShape.Circle, 78f, 0f, "Matriarch - Belly Flop"),
        (MireMatriarch, AttackKind.Melee, AttackAreaShape.Cone, 96f, 18f, "Matriarch - Tongue Lash"),
        (TempestRoc, AttackKind.Spell, AttackAreaShape.Circle, 96f, 0f, "Roc - Storm Call"),
        (TempestRoc, AttackKind.Spell, AttackAreaShape.Circle, 56f, 0f, "Roc - Lightning Strike"),
        (TempestRoc, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Roc - Feather Barrage"),
        (TempestRoc, AttackKind.Leap, AttackAreaShape.Circle, 60f, 0f, "Roc - Thunder Dive"),
    ];

    private static readonly VfxClipId[] s_bossAttackVfx =
    [
        VfxClipId.SmokeSlamLarge, VfxClipId.SpellPoisonLarge, VfxClipId.ShockwaveCircle, VfxClipId.ImpactHeavyLarge,
        VfxClipId.PoisonGasRing, VfxClipId.PoisonGasBurst, VfxClipId.AcidPool, VfxClipId.SplatterAcidLarge,
        VfxClipId.TwoColorStorm, VfxClipId.LightningStrikeLarge, VfxClipId.BlueLightningArc, VfxClipId.LightningBurstLarge,
    ];

    // (phase, progress) samples rendered left to right in each filmstrip row.
    private static readonly (AttackPhase Phase, float Progress, string Label)[] s_phaseSamples =
    [
        (AttackPhase.Windup, 0.05f, "WINDUP 0%"),
        (AttackPhase.Windup, 0.6f, "WINDUP 60%"),
        (AttackPhase.Windup, 1f, "WINDUP END"),
        (AttackPhase.Travel, 0.5f, "TRAVEL 50%"),
        (AttackPhase.Active, 0.1f, "ACTIVE"),
        (AttackPhase.Active, 0.9f, "ACTIVE END"),
        (AttackPhase.Recovery, 0.4f, "RECOVERY"),
    ];

    public static int Run(string outputDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDir);
        _ = Directory.CreateDirectory(outputDir);

        WindowSettings settings = new()
        {
            Title = "Carbon Art Showcase Capture",
            Width = (int)ShowcaseWidth,
            Height = 720,
            IsVSyncEnabled = false,
            IsResizable = false,
        };

        using GameWindow window = new(settings);
        bool rendered = false;
        string? failure = "the window drew no frame";

        window.Render += (w, _) =>
        {
            if (!rendered)
            {
                rendered = true;
                failure = RenderAndCapture(w, outputDir);
                w.Close();
            }
        };

        window.Run();
        if (failure is null)
        {
            return 0;
        }

        Console.Error.WriteLine($"showcase: {failure}");
        return 1;
    }

    /// <summary>Draws every sheet; returns why one could not be drawn, or <see langword="null"/> when all were.</summary>
    private static string? RenderAndCapture(IGameWindow window, string outputDir)
    {
        int w = window.Width;
        int h = window.Height;
        Matrix4x4 ortho = Matrix4x4.CreateOrthographicOffCenter(0f, w, h, 0f, -1f, 1f);

        VectorArtLibrary? art = VectorArtLibrary.LoadOrDefault();
        if (art is null)
        {
            return "no art: resources/art/catalog.cvg.json was not found above the tool or the working directory";
        }

        ItemRules itemRules = ItemRules.LoadShippedDefaults(); // offline capture tool: no server, so the shipped tables
        if (MissingArt(art, itemRules) is { } missing)
        {
            return $"the art has no {missing}, so some sheets cannot be drawn";
        }

        using GeometryBatch geom = new(window.Device);
        using SpriteBatch sprites = new(window.Device);
        (GameFontSet fonts, Texture2D whitePixel) = GameFontLoader.LoadSet(window.Device);
        BitmapFont font = fonts.Ui;

        try
        {
            // Sheet 1: Monsters Idle (Top) vs Attack + VFX (Bottom)
            window.Device.SetViewport(0, 0, (uint)w, (uint)h);
            window.Device.SetClearColor(new Vector4(0.08f, 0.10f, 0.14f, 1.0f));
            window.Device.Clear(ClearBufferMask.ColorBufferBit);

            int bandCount = Math.Max(s_monsterLineup.Length, s_biomeLineup.Length);
            (ushort, string, ActionAnimationKind, string, string)[] original = new (ushort, string, ActionAnimationKind, string, string)[s_monsterLineup.Length];
            for (int i = 0; i < s_monsterLineup.Length; i++)
            {
                (ushort archId, string atkClip, ActionAnimationKind vfxKind) = s_monsterLineup[i];
                MonsterArchetypeSpec spec = WorldActorCatalog.GetMonsterSpec(archId);
                original[i] = (archId, atkClip, vfxKind, spec.Name, string.Empty);
            }

            geom.Begin(ortho);
            DrawMonsterBand(geom, art, original, bandCount, idleFootY: 178f, attackFootY: 352f);
            DrawMonsterBand(geom, art, s_biomeLineup, bandCount, idleFootY: 500f, attackFootY: 666f);
            geom.End();

            sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
            ColorRgba black = new(0, 0, 0, 255);
            ColorRgba gold = new(250, 204, 21, 255);
            ColorRgba white = new(241, 245, 249, 255);
            ColorRgba green = new(163, 230, 53, 255);
            sprites.DrawOutlinedString(font, "CARBON MONSTER RIGS & ATTACK ANIMATION SHOWCASE", new Vector2(28f, 20f), gold, black, 1, 1.4f);
            sprites.DrawOutlinedString(font, "PER BAND - TOP: IDLE SILHOUETTE   |   BOTTOM: ARCHETYPE ATTACK + VFX", new Vector2(28f, 48f), white, black, 1, 1.0f);
            sprites.DrawOutlinedString(font, "BIOME SIGNATURE MONSTERS", new Vector2(28f, 386f), green, black, 1, 1.0f);
            DrawMonsterBandLabels(sprites, font, original, bandCount, idleFootY: 178f, attackFootY: 352f);
            DrawMonsterBandLabels(sprites, font, s_biomeLineup, bandCount, idleFootY: 500f, attackFootY: 666f);
            sprites.End();
            ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, "monsters_showcase.bmp"));
            CaptureWaterCreatures(window, art, geom, sprites, font, ortho, outputDir);

            // Sheet 1b: the round 4 monsters, same bands.
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            int round4Bands = Math.Max(s_round4LineupA.Length, s_round4LineupB.Length);
            geom.Begin(ortho);
            DrawMonsterBand(geom, art, s_round4LineupA, round4Bands, idleFootY: 178f, attackFootY: 352f);
            DrawMonsterBand(geom, art, s_round4LineupB, round4Bands, idleFootY: 500f, attackFootY: 666f);
            geom.End();
            sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
            sprites.DrawOutlinedString(font, "ROUND 4 MONSTERS - IDLE AND ATTACK", new Vector2(28f, 20f), gold, black, 1, 1.4f);
            DrawMonsterBandLabels(sprites, font, s_round4LineupA, round4Bands, idleFootY: 178f, attackFootY: 352f);
            DrawMonsterBandLabels(sprites, font, s_round4LineupB, round4Bands, idleFootY: 500f, attackFootY: 666f);
            sprites.End();
            ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, "monsters_showcase_round4.bmp"));

            // Sheet 2: every item, 48 per page (items_showcase.bmp, items_showcase_2.bmp, ...), with the tier backdrop.
            ReadOnlySpan<ItemArchetype> allItems = itemRules.Items.All;
            const int cols = 8;
            const int perPage = 48;
            int pages = (allItems.Length + perPage - 1) / perPage;
            for (int page = 0; page < pages; page++)
            {
                int first = page * perPage;
                int count = Math.Min(perPage, allItems.Length - first);
                window.Device.SetClearColor(new Vector4(0.09f, 0.11f, 0.15f, 1.0f));
                window.Device.Clear(ClearBufferMask.ColorBufferBit);

                geom.Begin(ortho);
                for (int i = 0; i < count; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    float bx = ItemColumnX(col);
                    float by = ItemRowY(row);
                    geom.FillRectangle(new RectangleF(bx - 32f, by - 32f, 64f, 64f), new ColorRgba(26, 32, 46, 230));
                    geom.DrawRectangle(new RectangleF(bx - 32f, by - 32f, 64f, 64f), new ColorRgba(71, 85, 105, 255), 1.5f);
                    if (art.TryGetItem(allItems[first + i].Id, out CompiledItemVectorArt? itemArt))
                    {
                        VectorRigRenderer.DrawItemIcon(geom, itemArt, new Vector2(bx, by), 50f);
                    }
                }

                geom.End();

                sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
                string title = $"CARBON ITEM CATALOG ({allItems.Length} ITEMS)  PAGE {page + 1}/{pages}";
                sprites.DrawOutlinedString(font, title, new Vector2(28f, 24f), gold, black, 1, 1.4f);
                for (int i = 0; i < count; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    float bx = ItemColumnX(col);
                    float by = ItemRowY(row);
                    DrawItemLabel(sprites, font, allItems[first + i].DisplayName, bx, by + 36f, white, black);
                }

                sprites.End();
                string fileName = page == 0 ? "items_showcase.bmp" : $"items_showcase_{page + 1}.bmp";
                ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, fileName));
            }

            RenderAttackPhaseSheet(window, geom, sprites, font, art, ortho, s_attackLineup, "MONSTER ATTACK PHASE TIMELINES", Path.Combine(outputDir, "monsters_attack_phases.bmp"));
            using (SpriteVfxLibrary vfx = SpriteVfxLibrary.Load(window.Device))
            {
                RenderAttackPhaseSheet(window, geom, sprites, font, art, ortho, s_bossAttackLineup, "WORLD BOSS ATTACK PATTERNS, TELEGRAPHS AND IMPACT VFX", Path.Combine(outputDir, "boss_attack_phases.bmp"), rowHeight: 52f, rigHeight: 42f, vfx, s_bossAttackVfx);
                BossShowcaseSheet.Render(window, geom, sprites, font, art, vfx, ortho, Path.Combine(outputDir, "bosses_showcase.bmp"));
                BossShowcaseSheet.RenderRound4(window, geom, sprites, font, art, vfx, ortho, Path.Combine(outputDir, "bosses_showcase_2.bmp"));
                BossShowcaseSheet.RenderCoreLandBosses(window, geom, sprites, font, art, vfx, ortho, Path.Combine(outputDir, "bosses_showcase_3.bmp"));
            }

            ArrivalFilmSheet.Render(window, geom, sprites, font, art, ortho, outputDir);
            RenderDayNightEliteSheet(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "monsters_day_night_elite.bmp"));
            ActFilmstrip.Render(window, geom, sprites, font, art, ortho, outputDir);
            HeroAttackFilmstrip.Render(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "hero_attacks.bmp"));
            HeroImpactFilmstrip.Render(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "hero_impact.bmp"));
            ActorsLootFilmstrip.Render(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "actors_loot.bmp"));
            FireWeatherSheet.Render(window, geom, sprites, font, ortho, Path.Combine(outputDir, "fire_weather.bmp"));
            ArenaFilmstrip.Render(window, geom, sprites, font, ortho, outputDir);
            FlightSheet.Render(window, geom, art, ortho, outputDir);
            MountsFilmstrip.Render(window, geom, sprites, font, art, Carbon.Desktop.VectorArt.Compilation.VectorArtValidator.TryFindArtRootDirectory()!, ortho, outputDir);
            BoatsFilmstrip.Render(window, geom, sprites, font, art, Carbon.Desktop.VectorArt.Compilation.VectorArtValidator.TryFindArtRootDirectory()!, ortho, outputDir);
            FishingFilmstrip.Render(window, geom, sprites, font, art, ortho, outputDir);
            HeroBodySheet.Render(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "hero_bodies.bmp"));
            VillagerSheet.Render(window, geom, sprites, font, art, ortho, outputDir);
            PetSheet.Render(window, geom, sprites, font, art, ortho, outputDir);
            StallSheet.Render(window, geom, sprites, font, art, ortho, outputDir);
            AnimationStateFilmstrip.Render(window, geom, sprites, font, art, ortho, outputDir);
            CropSheet.Render(window, geom, sprites, font, art, ortho, outputDir);
            HeroStyleSheet.Render(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "hero_styles.bmp"), Path.Combine(outputDir, "hero_armour.bmp"));

            // Prompt #19: forge sheen and enchant aura review (icons, then held weapons at one world unit per pixel).
            window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            geom.Begin(ortho);
            GearEffectsSheet.DrawIconGeometry(geom, art, itemRules);
            geom.End();
            sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
            GearEffectsSheet.DrawIconBadges(sprites, font);
            DrawGearSheetLabels(sprites, font);
            sprites.End();
            ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, "gear_effects_icons.bmp"));

            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            using (NineSliceUiSkin skin = NineSliceUiSkin.Load(window.Device))
            using (GameFontSet cellFonts = new(font))
            {
                GearEffectsSheet.DrawCells(geom, sprites, skin, cellFonts, art, itemRules, in ortho);
            }

            ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, "item_cells.bmp"));

            for (int frame = 0; frame < 3; frame++)
            {
                window.Device.Clear(ClearBufferMask.ColorBufferBit);
                geom.Begin(ortho);
                GearEffectsSheet.DrawHeldGeometry(geom, art, itemRules, GearEffectsSheet.StillTime + (frame * 0.45f));
                geom.End();
                ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, $"gear_effects_held_{frame}.bmp"));
            }
        }
        finally
        {
            fonts.Dispose();
            whitePixel.Dispose();
        }

        return null;
    }

    // The filmstrip and gear sheets skip themselves without these.
    private static string? MissingArt(VectorArtLibrary art, ItemRules rules) =>
        art.DefaultCharacterRig is null ? "character rig"
        : !art.TryGetMonster(WorldActorCatalog.WildSlime, out _) ? "wild slime rig"
        : !art.TryGetItem(rules.ItemCatalog.ResolveId("iron_sword"), out _) ? "iron_sword"
        : null;

    private static readonly ushort[] s_dayNightLineup =
    [
        WorldActorCatalog.WildSlime,
        WorldActorCatalog.SlimeKing,
        WorldActorCatalog.OrcShaman,
        WorldActorCatalog.OrcWarlord,
        WorldActorCatalog.FrostWolf,
        WorldActorCatalog.SkeletonArcher,
        WorldActorCatalog.RockGolem,
        WorldActorCatalog.AshWraith,
        WorldActorCatalog.CrimsonDemon,
    ];

    private static void RenderDayNightEliteSheet(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        string path)
    {
        const float FirstX = 90f;
        const float Spacing = 137f;
        const float DayFootY = 300f;
        const float NightFootY = 620f;
        const float Scale = 2.6f; // rigs are drawn at world height x Scale so relative sizes (elites are bigger) stay honest

        window.Device.SetClearColor(new Vector4(0.06f, 0.07f, 0.10f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);

        geom.Begin(ortho);
        geom.FillRectangle(new RectangleF(16f, 70f, window.Width - 32f, 268f), new ColorRgba(92, 128, 92, 255));
        geom.FillRectangle(new RectangleF(16f, 390f, window.Width - 32f, 268f), new ColorRgba(16, 22, 46, 255));
        for (int i = 0; i < s_dayNightLineup.Length; i++)
        {
            ushort archId = s_dayNightLineup[i];
            if (!art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = FirstX + (i * Spacing);
            RigOverlay elite = rig.IsElite ? RigOverlay.EliteCrown : RigOverlay.None;
            float height = rig.WorldHeight * Scale;

            geom.FillCircle(new Vector2(cx, DayFootY), 20f, new ColorRgba(0, 0, 0, 70), 16);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, DayFootY), Direction8.South, "idle", 0.2f, isNormalized: false,
                targetHeightOverride: height, overlays: elite, overlayTime: 0.4f + i);

            geom.FillCircle(new Vector2(cx, NightFootY), 20f, new ColorRgba(0, 0, 0, 110), 16);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, NightFootY), Direction8.South, "idle", 0.2f, isNormalized: false,
                targetHeightOverride: height, overlays: elite | RigOverlay.NightGlow, overlayTime: 0.4f + i);
        }

        geom.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        sprites.DrawOutlinedString(font, "MONSTERS: DAY VS NIGHT, NORMAL VS ELITE (RIG OVERLAYS, NO LIGHTS)", new Vector2(24f, 22f), gold, black, 1, 1.2f);
        sprites.DrawOutlinedString(font, "DAY", new Vector2(28f, 80f), white, black, 1, 1.1f);
        sprites.DrawOutlinedString(font, "NIGHT: EYE GLOW + AURA", new Vector2(28f, 400f), white, black, 1, 1.1f);
        for (int i = 0; i < s_dayNightLineup.Length; i++)
        {
            if (!art.TryGetMonster(s_dayNightLineup[i], out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = FirstX + (i * Spacing);
            sprites.DrawOutlinedString(font, rig.Title, new Vector2(cx - 50f, DayFootY + 12f), white, black, 1, 0.8f);
            sprites.DrawOutlinedString(font, rig.Title, new Vector2(cx - 50f, NightFootY + 12f), white, black, 1, 0.8f);
            if (rig.IsElite)
            {
                sprites.DrawOutlinedString(font, "ELITE", new Vector2(cx - 18f, DayFootY + 30f), gold, black, 1, 0.8f);
                sprites.DrawOutlinedString(font, "ELITE", new Vector2(cx - 18f, NightFootY + 30f), gold, black, 1, 0.8f);
            }
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static void RenderAttackPhaseSheet(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        (ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, string Label)[] lineup,
        string title,
        string path,
        float rowHeight = 68f,
        float rigHeight = 58f,
        SpriteVfxLibrary? vfx = null,
        VfxClipId[]? impactVfx = null)
    {
        const float FirstColX = 250f;
        const float ColWidth = 146f;
        float firstRowY = rowHeight < 68f ? 86f : 84f;

        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);

        geom.Begin(ortho);
        for (int row = 0; row < lineup.Length; row++)
        {
            for (int col = 0; col < s_phaseSamples.Length; col++)
            {
                float bx = FirstColX + (col * ColWidth);
                float by = firstRowY + (row * rowHeight) + rowHeight - 20f;
                geom.FillRectangle(new RectangleF(bx - 70f, by - rowHeight + 12f, 140f, rowHeight - 4f), new ColorRgba(20, 26, 38, 255));
            }
        }

        for (int row = 0; row < lineup.Length; row++)
        {
            (ushort archId, AttackKind kind, AttackAreaShape shape, float worldRadius, float halfDeg, _) = lineup[row];
            if (!art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            string clip = MonsterAttackAnimator.ResolveClip(rig, kind);
            AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) ? anim.PhaseMarks : AttackPhaseMarks.Default;
            float footY = firstRowY + (row * rowHeight) + rowHeight - 20f;
            float worldToSheet = rigHeight / MathF.Max(1f, rig.WorldHeight);
            float radius = MathF.Min(40f * rowHeight / 68f, worldRadius * worldToSheet); // clamped so neighbouring cells stay readable
            for (int col = 0; col < s_phaseSamples.Length; col++)
            {
                (AttackPhase phase, float progress, _) = s_phaseSamples[col];
                Vector2 foot = new(FirstColX + (col * ColWidth), footY);
                Vector2 target = kind == AttackKind.Projectile ? foot + new Vector2(62f, -4f) : foot + new Vector2(MathF.Min(46f, radius + 10f), 0f);
                float seconds = phase == AttackPhase.Windup ? 0.6f : 0.3f; // typical phase lengths, so the strike flash and the warning rim show
                AttackPhaseView view = new(kind, phase, progress, target, Vector2.UnitX, radius, halfDeg * (MathF.PI / 180f), shape, PhaseSeconds: seconds,
                    StrikeSeconds: phase == AttackPhase.Active ? progress * seconds : null);
                AttackTelegraphRenderer.Draw(geom, foot, view, 0.2f + (col * 0.37f));
                geom.FillCircle(foot, 9f, new ColorRgba(0, 0, 0, 90), 14);
                VectorRigRenderer.DrawEntityRig(
                    geom,
                    rig,
                    foot,
                    Direction8.East,
                    clip,
                    MonsterAttackAnimator.ToClipTime(phase, progress, in marks),
                    isNormalized: true,
                    targetHeightOverride: rigHeight);
            }
        }

        geom.End();

        if (vfx is not null && impactVfx is not null)
        {
            DrawPhaseImpactVfx(sprites, art, ortho, lineup, impactVfx, vfx, firstRowY, rowHeight, rigHeight, additivePass: false);
            DrawPhaseImpactVfx(sprites, art, ortho, lineup, impactVfx, vfx, firstRowY, rowHeight, rigHeight, additivePass: true);
        }

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(125, 211, 252, 255);
        sprites.DrawOutlinedString(font, title, new Vector2(24f, 18f), gold, black, 1, 1.2f);
        for (int col = 0; col < s_phaseSamples.Length; col++)
        {
            sprites.DrawOutlinedString(font, s_phaseSamples[col].Label, new Vector2(FirstColX - 44f + (col * ColWidth), 62f), cyan, black, 1, 0.85f);
        }

        for (int row = 0; row < lineup.Length; row++)
        {
            (ushort archId, AttackKind kind, _, _, _, string label) = lineup[row];
            string clip = art.TryGetMonster(archId, out CompiledVectorRig? rig) ? MonsterAttackAnimator.ResolveClip(rig, kind) : "-";
            float y = firstRowY + (row * rowHeight) + 10f;
            sprites.DrawOutlinedString(font, label, new Vector2(16f, y), white, black, 1, 0.9f);
            sprites.DrawOutlinedString(font, $"clip: {clip}", new Vector2(16f, y + 20f), gold, black, 1, 0.8f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    // The shipped impact sprite (visualVfxId) on the Active and Recovery columns, placed where the client spawns it:
    // at the locked target for Spell/Leap, just ahead of the attacker otherwise.
    private static void DrawPhaseImpactVfx(
        SpriteBatch sprites,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        (ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, string Label)[] lineup,
        VfxClipId[] impactVfx,
        SpriteVfxLibrary vfx,
        float firstRowY,
        float rowHeight,
        float rigHeight,
        bool additivePass)
    {
        const float FirstColX = 250f;
        const float ColWidth = 146f;
        sprites.Begin(DepthSortMode.Immediate, additivePass ? BlendState.Additive : BlendState.NonPremultiplied, transformMatrix: ortho);
        for (int row = 0; row < lineup.Length && row < impactVfx.Length; row++)
        {
            (ushort archId, AttackKind kind, _, float worldRadius, _, _) = lineup[row];
            if (!vfx.TryGet(impactVfx[row], out SpriteVfxLibrary.LoadedClip clip) || clip.DefaultAdditive != additivePass ||
                !art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float footY = firstRowY + (row * rowHeight) + rowHeight - 20f;
            float radius = MathF.Min(40f * rowHeight / 68f, worldRadius * (rigHeight / MathF.Max(1f, rig.WorldHeight)));
            for (int col = 0; col < s_phaseSamples.Length; col++)
            {
                (AttackPhase phase, float progress, _) = s_phaseSamples[col];
                if (phase is not (AttackPhase.Active or AttackPhase.Recovery))
                {
                    continue;
                }

                Vector2 foot = new(FirstColX + (col * ColWidth), footY);
                Vector2 at = kind switch
                {
                    AttackKind.Spell or AttackKind.Leap => foot + new Vector2(MathF.Min(46f, radius + 10f), 0f),
                    AttackKind.Projectile => foot + new Vector2(22f, -rigHeight * 0.5f),
                    AttackKind.Melee or _ => foot + new Vector2(26f, -rigHeight * 0.35f),
                };
                float life = phase == AttackPhase.Recovery ? 0.75f : 0.15f + (progress * 0.35f);
                RectangleF src = clip.Frames[Math.Clamp((int)(life * clip.Frames.Length), 0, clip.Frames.Length - 1)];
                float size = Math.Clamp(radius * 2.2f, 36f, 74f);
                float scale = size / MathF.Max(1f, src.Width);
                sprites.Draw(clip.Texture, at, src, ColorRgba.White, 0f, clip.Origin, new Vector2(scale, scale), 0f);
            }
        }

        sprites.End();
    }

    private const float ShowcaseWidth = 1280f;

    private static float BandColumnX(int index, int columns) => 80f + (index * ((ShowcaseWidth - 160f) / Math.Max(1, columns - 1)));

    private static void DrawMonsterBand(
        GeometryBatch geom,
        VectorArtLibrary art,
        ReadOnlySpan<(ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop)> lineup,
        int columns,
        float idleFootY,
        float attackFootY)
    {
        const float RigHeight = 82f;
        for (int i = 0; i < lineup.Length; i++)
        {
            (ushort archId, string atkClip, ActionAnimationKind vfxKind, _, _) = lineup[i];
            if (!art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = BandColumnX(i, columns);
            geom.FillCircle(new Vector2(cx, idleFootY), 22f, new ColorRgba(24, 30, 42, 220), 16);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, idleFootY), Direction8.South, "idle", 0.25f, isNormalized: false, targetHeightOverride: RigHeight);
            geom.FillCircle(new Vector2(cx, attackFootY), 22f, new ColorRgba(42, 24, 32, 220), 16);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, attackFootY), Direction8.East, atkClip, 0.55f, isNormalized: true, targetHeightOverride: RigHeight);
            ActionVfxRenderer.DrawActionTrail(geom, new Vector2(cx + 10f, attackFootY - 30f), vfxKind, Vector2.UnitX, 0.52f, comboStep: 0);
        }
    }

    private static void DrawMonsterBandLabels(
        SpriteBatch sprites,
        BitmapFont font,
        ReadOnlySpan<(ushort ArchetypeId, string AttackClip, ActionAnimationKind VfxKind, string Name, string Drop)> lineup,
        int columns,
        float idleFootY,
        float attackFootY)
    {
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(125, 211, 252, 255);
        for (int i = 0; i < lineup.Length; i++)
        {
            (_, string atkClip, _, string name, string drop) = lineup[i];
            float cx = BandColumnX(i, columns);
            DrawCentered(sprites, font, name, cx, idleFootY + 12f, white, black, 1.0f);
            if (drop.Length > 0)
            {
                DrawCentered(sprites, font, $"Drop: {drop}", cx, idleFootY + 32f, gold, black, 0.8f);
            }
            DrawCentered(sprites, font, $"Clip: {atkClip}", cx, attackFootY + 6f, cyan, black, 0.85f);
        }
    }

    private static void DrawGearSheetLabels(SpriteBatch sprites, BitmapFont font)
    {
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(226, 232, 240, 255);
        sprites.DrawOutlinedString(font, "FORGE (ITEM SHEEN) AND ENCHANT (AURA)", new Vector2(24f, 14f), gold, black, 1, 1.2f);
        sprites.DrawOutlinedString(font, "Weapon +0..+10", new Vector2(24f, 70f), white, black, 1, 0.85f);
        sprites.DrawOutlinedString(font, "Armour +0..+10", new Vector2(24f, 140f), white, black, 1, 0.85f);
        sprites.DrawOutlinedString(font, "Enchant 1-4 lines", new Vector2(24f, 230f), white, black, 1, 0.85f);
        sprites.DrawOutlinedString(font, "Combined", new Vector2(24f, 450f), white, black, 1, 0.85f);
        sprites.DrawOutlinedString(font, "Motion (+10, 4 mixed)", new Vector2(24f, 576f), white, black, 1, 0.85f);
        string[] kinds = ["Offense", "Defense", "Utility", "Mixed"];
        for (int k = 0; k < kinds.Length; k++)
        {
            sprites.DrawOutlinedString(font, kinds[k], GearEffectsSheet.AuraHeaderAnchor(k), white, black, 1, 0.75f);
        }

        string[] combined = ["+10 / 4 offense", "+10 / 4 defense", "+9 / 3 mixed", "+7 / 2 utility", "+5 / 1 offense", "+10 / 4 mixed"];
        for (int i = 0; i < combined.Length && i < GearEffectsSheet.CombinedCount; i++)
        {
            sprites.DrawOutlinedString(font, combined[i], GearEffectsSheet.CombinedLabelAnchor(i), white, black, 1, 0.7f);
        }

        ReadOnlySpan<float> times = GearEffectsSheet.MotionTimes;
        for (int i = 0; i < times.Length; i++)
        {
            string t = string.Create(CultureInfo.InvariantCulture, $"t={times[i]:0.0}");
            sprites.DrawOutlinedString(font, t, GearEffectsSheet.MotionLabelAnchor(i), white, black, 1, 0.7f);
        }
    }

    // Item catalogue grid: 8 columns of 150px, rows of 104px (box 64px, then up to two label lines).
    private static float ItemColumnX(int col) => 76f + (col * 150f);

    private static float ItemRowY(int row) => 108f + (row * 104f);

    // One label size for every item; a name wider than its column wraps at the space nearest its middle
    // instead of shrinking, so neighbouring labels never touch.
    private static void DrawItemLabel(SpriteBatch sprites, BitmapFont font, string label, float cx, float y, ColorRgba color, ColorRgba outline)
    {
        const float Scale = 0.8f;
        const float MaxWidth = 132f;
        const float LineStep = 13f;
        if (font.MeasureString(label, scale: Scale).Width <= MaxWidth)
        {
            DrawCentered(sprites, font, label, cx, y, color, outline, Scale);
            return;
        }

        int split = -1;
        for (int i = 0; i < label.Length; i++)
        {
            if (label[i] == ' ' && (split < 0 || Math.Abs(i - (label.Length / 2)) < Math.Abs(split - (label.Length / 2))))
            {
                split = i;
            }
        }

        if (split < 0)
        {
            DrawCentered(sprites, font, label, cx, y, color, outline, Scale * MaxWidth / font.MeasureString(label, scale: Scale).Width);
            return;
        }

        DrawCentered(sprites, font, label[..split], cx, y, color, outline, Scale);
        DrawCentered(sprites, font, label[(split + 1)..], cx, y + LineStep, color, outline, Scale);
    }

    private static void DrawCentered(SpriteBatch sprites, BitmapFont font, string text, float cx, float y, ColorRgba color, ColorRgba outline, float scale)
    {
        float width = font.MeasureString(text, scale: scale).Width;
        sprites.DrawOutlinedString(font, text, new Vector2(cx - (width * 0.5f), y), color, outline, 1, scale);
    }

    private static void CaptureWaterCreatures(
        IGameWindow window,
        VectorArtLibrary art,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        Matrix4x4 ortho,
        string outputDir)
    {
        int w = window.Width;
        int h = window.Height;
        window.Device.SetClearColor(new Vector4(0.03f, 0.12f, 0.18f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);

        geom.Begin(ortho);
        float step = w / (float)(s_waterLineup.Length + 1);
        for (int i = 0; i < s_waterLineup.Length; i++)
        {
            (ushort archId, string atkClip, _, _) = s_waterLineup[i];
            if (!art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = step * (i + 1);
            geom.FillCircle(new Vector2(cx, 258f), 40f, new ColorRgba(14, 64, 84, 230), 20);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, 258f), Direction8.South, "idle", 0.25f, isNormalized: false, targetHeightOverride: 120f);
            geom.FillCircle(new Vector2(cx, 540f), 40f, new ColorRgba(10, 40, 66, 230), 20);
            VectorRigRenderer.DrawEntityRig(geom, rig, new Vector2(cx, 540f), Direction8.East, atkClip, 0.5f, isNormalized: true, targetHeightOverride: 120f);
        }

        geom.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(103, 232, 249, 255);
        sprites.DrawOutlinedString(font, "CARBON WATER CREATURES", new Vector2(28f, 24f), cyan, black, 1, 1.4f);
        sprites.DrawOutlinedString(font, "TOP ROW: IDLE   |   BOTTOM ROW: ATTACK", new Vector2(28f, 52f), white, black, 1, 1.0f);
        for (int i = 0; i < s_waterLineup.Length; i++)
        {
            (_, string atkClip, string name, string habitat) = s_waterLineup[i];
            float cx = step * (i + 1);
            sprites.DrawOutlinedString(font, name, new Vector2(cx - 52f, 306f), white, black, 1, 1.0f);
            sprites.DrawOutlinedString(font, habitat, new Vector2(cx - 52f, 328f), cyan, black, 1, 0.85f);
            sprites.DrawOutlinedString(font, $"Clip: {atkClip}", new Vector2(cx - 48f, 592f), new ColorRgba(125, 211, 252, 255), black, 1, 0.9f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, w, h, Path.Combine(outputDir, "water_creatures.bmp"));
    }
}
