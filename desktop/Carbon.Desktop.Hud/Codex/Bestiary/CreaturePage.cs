// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>The page of the chosen creature: its stage, its numbers, the way of knowledge and the places it lives.</summary>
internal sealed class CreaturePage
{
    private const float FigureSide = 176f;
    private const float FloorShare = 0.28f;
    private const float LinesTop = 42f;
    private const float LineHeight = 18f;
    private const float GaugeTop = 104f;

    private readonly CachedText _levelText = new();
    private readonly CachedText _wayText = new();
    private readonly IWorldCombatView _combat;
    private readonly ICodexSession _codex;

    public CreaturePage(IWorldCombatView combat, ICodexSession codex)
    {
        _combat = combat;
        _codex = codex;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame, CodexBestiaryLayout layout, in CreatureStudy study)
    {
        RectangleF stage = layout.Stage(study.Places);
        skin.DrawFill(spriteBatch, in stage, UiPalette.GlassCell);
        if (this.TryFloor(in study, out BiomeKind land))
        {
            ColorRgba ground = MinimapPalette.GetBiomeColor(land, frame.Art);
            float depth = MathF.Round(stage.Height * FloorShare);
            skin.DrawFill(
                spriteBatch, new RectangleF(stage.X, stage.Bottom - depth, stage.Width, depth),
                new ColorRgba((byte)(ground.R / 2), (byte)(ground.G / 2), (byte)(ground.B / 2), 255));
        }

        KnowledgeWay way = new(study.Knows);
        RectangleF gauge = Gauge(layout);
        UiGauge.Draw(spriteBatch, skin, in gauge, way.Share, UiPalette.Ember);
        for (int i = 0; i < way.Marks; i++)
        {
            float x = gauge.X + MathF.Round(gauge.Width * way.Mark(i)) - 2f;
            skin.DrawFill(spriteBatch, new RectangleF(x, gauge.Y - 3f, 2f, gauge.Height + 6f), UiPalette.TextMuted);
        }

        for (int i = 0; i < study.Places; i++)
        {
            RectangleF row = layout.PlaceRect(i, study.Places);
            UiRow.Draw(spriteBatch, skin, in row, frame.Mouse is { } point && row.Contains(point));
            BiomeKind biome = study.Monster.PreferredBiomes[i];
            ColorRgba swatch = CodexDiscovery.Biome(_combat, _codex, biome) ? MinimapPalette.GetBiomeColor(biome,
                frame.Art) : UiPalette.GlassCell;
            skin.DrawFill(spriteBatch, new RectangleF(row.X + 8f, row.Y + 6f, 12f, 12f), swatch);
        }
    }

    public static void DrawGeometry(GeometryBatch batch, in CodexFrame frame, CodexBestiaryLayout layout, in CreatureStudy study)
    {
        if (frame.Art is not { } art)
        {
            return;
        }

        RectangleF stage = layout.Stage(study.Places);
        float side = MathF.Min(FigureSide, stage.Height * 1.1f);
        CreatureFigure.Draw(
            batch, art, study.Monster.ArchetypeId, study.Knows.Seen,
            new Vector2(stage.X + (stage.Width * 0.5f), stage.Y + (stage.Height * 0.5f)), side, in stage,
            frame.ReduceMotion ? 0f : frame.Time);
    }

    public void DrawText(SpriteBatch spriteBatch, in CodexFrame frame, CodexBestiaryLayout layout, in CreatureStudy study)
    {
        BitmapFont font = frame.Font;
        RectangleF facts = layout.Facts;
        CodexText.At(
            spriteBatch, font, CreatureCell.Name(in study), facts.X, facts.Y, facts.Width, UiPalette.TextWarm, UiMetrics.TitleScale);
        MonsterDefinition monster = study.Monster;
        if (study.Knows.Seen)
        {
            string level = !monster.HasLevelCap || monster.MaxLevel <= monster.MinLevel
                ? _levelText.Format("codex.level_unbounded", new TextArg("min", monster.MinLevel))
                : _levelText.Format("codex.level_range", new TextArg("min", monster.MinLevel), new TextArg("max", monster.MaxLevel));
            CodexText.At(spriteBatch, font, level, facts.X, facts.Y + 24f, facts.Width, UiPalette.TextMuted);
        }

        Line(spriteBatch, font, facts, 0, "attribute.max_health", monster.Stats.Hp, study.Knows.Traits);
        Line(spriteBatch, font, facts, 1, "stat.atk", monster.Stats.Damage, study.Knows.Traits);
        Line(spriteBatch, font, facts, 2, "stat.def", monster.Stats.Armor, study.Knows.Traits);
        KnowledgeWay way = new(study.Knows);
        CodexText.At(
            spriteBatch, font, _wayText.Format(way.Key, new TextArg("count", way.Count)),
            facts.X, Gauge(layout).Bottom + 6f, facts.Width, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        this.DrawPlaces(spriteBatch, in frame, layout, in study);
    }

    /// <summary>Opens the atlas at the place under <paramref name="point"/>.</summary>
    public static bool HandleClick(Vector2 point, CodexBestiaryLayout layout, in CreatureStudy study, CodexModalState state)
    {
        for (int i = 0; i < study.Places; i++)
        {
            if (layout.PlaceRect(i, study.Places).Contains(point))
            {
                state.SelectedBiomeIndex = (int)study.Monster.PreferredBiomes[i];
                state.ActiveTab = CodexModalTab.Biomes;
                return true;
            }
        }

        return false;
    }

    public static void CollectFocus(HudFocusTargets targets, CodexBestiaryLayout layout, in CreatureStudy study)
    {
        for (int i = 0; i < study.Places; i++)
        {
            targets.Add(layout.PlaceRect(i, study.Places));
        }
    }

    private static RectangleF Gauge(CodexBestiaryLayout layout) =>
        new(layout.Facts.X, layout.Facts.Y + GaugeTop, layout.Facts.Width, UiGauge.Thin);

    // A land says where the creature lives, so it shows only once the places do.
    private bool TryFloor(in CreatureStudy study, out BiomeKind land)
    {
        for (int i = 0; i < study.Places; i++)
        {
            land = study.Monster.PreferredBiomes[i];
            if (CodexDiscovery.Biome(_combat, _codex, land))
            {
                return true;
            }
        }

        land = default;
        return false;
    }

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, in RectangleF facts, int index, string key, float value, bool known)
    {
        RectangleF row = new(facts.X, facts.Y + LinesTop + (index * LineHeight), facts.Width, LineHeight);
        CodexText.Middle(spriteBatch, font, GameText.Get(key), in row, UiPalette.TextMuted);
        if (known)
        {
            CodexText.Count(spriteBatch, font, (long)MathF.Round(value), in row, UiPalette.TextPrimary, UiMetrics.BodyScale);
        }
        else
        {
            CodexText.At(spriteBatch, font, "?", row.Right - 8f, row.Y + 1f, 10f, UiPalette.TextMuted);
        }
    }

    private void DrawPlaces(SpriteBatch spriteBatch, in CodexFrame frame, CodexBestiaryLayout layout, in CreatureStudy study)
    {
        BitmapFont font = frame.Font;
        RectangleF first = layout.PlaceRect(0, study.Places);
        float width = frame.Layout.RightPane.Width - (UiMetrics.CardInset * 2f);
        CodexText.At(spriteBatch, font, GameText.Get("codex.places_header"), first.X, layout.PlacesCaptionY(study.Places), width, UiPalette.TextWarm);
        if (!study.Knows.Traits)
        {
            CodexText.At(spriteBatch, font, GameText.Get("codex.unknown_entry"), first.X, first.Y + 3f, width, UiPalette.TextMuted);
        }

        for (int i = 0; i < study.Places; i++)
        {
            BiomeKind biome = study.Monster.PreferredBiomes[i];
            RectangleF row = layout.PlaceRect(i, study.Places);
            CodexText.Middle(
                spriteBatch,
                font,
                GameText.Get(CodexDiscovery.BiomeNameKey(_combat, _codex, biome)),
                new RectangleF(row.X + 28f, row.Y, row.Width - 36f, row.Height),
                CodexDiscovery.Biome(_combat, _codex, biome) ? UiPalette.TextPrimary : UiPalette.TextMuted);
        }
    }
}
