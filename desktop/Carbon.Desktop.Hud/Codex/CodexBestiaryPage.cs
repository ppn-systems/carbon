// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Fonts.Rendering;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The bestiary (ADR-079): the filtered monsters, and of the chosen one as much as its kills have taught.</summary>
internal sealed class CodexBestiaryPage : ICodexPage
{
    private static readonly string[] s_filterKeys = ["codex.filter.all", "codex.filter.overworld", "codex.filter.cavern", "codex.filter.bosses"];

    private readonly List<MonsterDefinition> _monsters = new(64);
    private readonly UiScrollBar _bar = new();
    private readonly ItemCardPopup _card = new(comparesHeld: false);

    // Built when an input changes, not on every frame.
    private readonly CachedText _killsText = new();
    private readonly CachedText _levelText = new();
    private readonly CachedText _attributesText = new();
    private readonly CachedText _tierTwoText = new();
    private readonly CachedText _tierThreeText = new();

    public void Prepare(in CodexFrame frame) => this.Rebuild(frame.Layout, frame.State, frame.World);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.Draw(spriteBatch, skin, in chip, (int)state.BestiaryFilter == f, Over(chip, frame.Mouse));
        }

        MonsterDefinition? chosen = this.Chosen(state);
        UiRowList rows = layout.Rows(state.BestiaryScroll);
        for (int i = state.BestiaryScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            UiRow.Draw(spriteBatch, skin, in row, Over(row, frame.Mouse), _monsters[i].ArchetypeId == chosen?.ArchetypeId);
            if (_monsters[i].IsBoss)
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(row.X + 14f, row.Y + (row.Height * 0.5f)), UiPalette.TextWarm);
            }
        }

        _bar.Draw(spriteBatch, skin, layout.Track, state.BestiaryScroll, frame.Mouse);
        if (chosen is null)
        {
            return;
        }

        CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(frame.World, chosen);
        skin.DrawFill(spriteBatch, layout.Portrait, UiPalette.GlassCell);
        for (int i = 0; knows.Traits && i < chosen.PreferredBiomes.Count && i < CodexBestiaryLayout.HabitatRows; i++)
        {
            RectangleF row = layout.HabitatRect(i);
            UiRow.Draw(spriteBatch, skin, in row, Over(row, frame.Mouse));
            BiomeKind biome = chosen.PreferredBiomes[i];
            ColorRgba swatch = CodexDiscovery.Biome(frame.World, biome) ? MinimapPalette.GetBiomeColor(biome, frame.Art) : UiPalette.GlassCell;
            skin.DrawFill(spriteBatch, new RectangleF(row.X + 8f, row.Y + 6f, 12f, 12f), swatch);
        }

        ReadOnlySpan<ushort> drops = knows.Drops ? frame.World.Codex.View.GetUnlockedDrops(chosen.ArchetypeId) : default;
        for (int d = 0; d < drops.Length && d < CodexBestiaryLayout.Cells; d++)
        {
            RectangleF cell = layout.DropRect(d);
            ItemCell.Draw(spriteBatch, skin, in cell, DropState(frame, drops[d], cell));
        }
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        if (this.Chosen(frame.State) is not { } chosen || frame.Art is null)
        {
            return;
        }

        CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(frame.World, chosen);
        if (frame.Art.TryGetMonster(chosen.ArchetypeId, out CompiledVectorRig? rig) && rig is not null)
        {
            // A monster never met stands as a shadow.
            ColorRgba shade = new(20, 24, 30, 255);
            CharacterPalette palette = knows.Seen ? CharacterPalette.Default : new CharacterPalette(shade, shade, shade, shade, shade, 0, 0);
            RectangleF box = layout.Portrait;
            VectorRigRenderer.DrawPortraitRig(
                batch,
                rig,
                new Vector2(box.X + (box.Width * 0.5f), box.Y + (box.Height * 0.54f)),
                box.Width * 0.76f,
                Direction8.South,
                "idle",
                knows.Seen ? frame.Time : 0f,
                palette: palette,
                art: frame.Art);
        }

        ReadOnlySpan<ushort> drops = knows.Drops ? frame.World.Codex.View.GetUnlockedDrops(chosen.ArchetypeId) : default;
        for (int d = 0; d < drops.Length && d < CodexBestiaryLayout.Cells; d++)
        {
            RectangleF cell = layout.DropRect(d);
            ItemCell.DrawIcon(batch, frame.Art, in cell, DropState(frame, drops[d], cell), frame.Time, frame.Quality);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        BitmapFont font = frame.Font;
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.DrawText(spriteBatch, font, GameText.Get(s_filterKeys[f]), in chip, (int)state.BestiaryFilter == f);
        }

        UiRowList rows = layout.Rows(state.BestiaryScroll);
        for (int i = state.BestiaryScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            MonsterDefinition monster = _monsters[i];
            CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(frame.World, monster);
            RectangleF text = new(row.X + 24f, row.Y, row.Width - 24f - 48f, row.Height);
            CodexText.Middle(
                spriteBatch,
                font,
                knows.Seen ? GameText.MonsterName(monster.Id, monster.DisplayName) : GameText.Get("codex.unknown_entry"),
                in text,
                knows.Seen ? UiPalette.TextPrimary : UiPalette.TextMuted);
            if (knows.Kills > 0U)
            {
                CodexText.Count(spriteBatch, font, knows.Kills, new RectangleF(row.X, row.Y, row.Width - 8f, row.Height), UiPalette.TextMuted);
            }
        }

        if (this.Chosen(state) is { } chosen)
        {
            this.DrawFacts(spriteBatch, skin, in frame, layout, chosen);
        }
    }

    public void DrawOverlay(SpriteBatch spriteBatch, GeometryBatch geometryBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        if (frame.Mouse is not { } mouse || this.Chosen(frame.State) is not { } chosen || !CodexMonsterKnowledge.Of(frame.World, chosen).Drops)
        {
            _card.Hide();
            return;
        }

        ReadOnlySpan<ushort> drops = frame.World.Codex.View.GetUnlockedDrops(chosen.ArchetypeId);
        for (int d = 0; d < drops.Length && d < CodexBestiaryLayout.Cells; d++)
        {
            RectangleF cell = layout.DropRect(d);
            if (cell.Contains(mouse))
            {
                ItemSlot item = CodexItemDetail.Sample(frame.World, drops[d]);
                _card.Render(
                    spriteBatch, geometryBatch, skin, frame.Fonts, frame.Art, frame.ScreenProj, frame.World, in item, in cell,
                    frame.ViewportWidth, frame.ViewportHeight, frame.Time, frame.Quality);
                return;
            }
        }

        _card.Hide();
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        CodexBestiaryLayout layout = new(modal);
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            if (layout.FilterRect(f).Contains(point))
            {
                state.BestiaryFilter = (CodexBestiaryFilter)f;
                _ = state.BestiaryScroll.MoveTo(0);
                this.Rebuild(modal, state, world);
                state.SelectedMonsterArchetypeId = _monsters.Count > 0 ? _monsters[0].ArchetypeId : (ushort)0;
                return;
            }
        }

        this.Rebuild(modal, state, world);
        if (_bar.HandlePointer(layout.Track, state.BestiaryScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Rows(state.BestiaryScroll).TryHit(point, out int index))
        {
            state.SelectedMonsterArchetypeId = _monsters[index].ArchetypeId;
            return;
        }

        if (this.Chosen(state) is not { } chosen)
        {
            return;
        }

        CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(world, chosen);
        for (int i = 0; knows.Traits && i < chosen.PreferredBiomes.Count && i < CodexBestiaryLayout.HabitatRows; i++)
        {
            if (layout.HabitatRect(i).Contains(point))
            {
                state.SelectedBiomeIndex = (int)chosen.PreferredBiomes[i];
                state.ActiveTab = CodexModalTab.Biomes;
                return;
            }
        }

        ReadOnlySpan<ushort> drops = knows.Drops ? world.Codex.View.GetUnlockedDrops(chosen.ArchetypeId) : default;
        for (int d = 0; d < drops.Length && d < CodexBestiaryLayout.Cells; d++)
        {
            if (layout.DropRect(d).Contains(point))
            {
                state.ShowItem(drops[d]);
                return;
            }
        }
    }

    public void Scroll(int rows, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        this.Rebuild(layout, state, world);
        _ = state.BestiaryScroll.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state) =>
        _ = _bar.HandlePointer(new CodexBestiaryLayout(layout).Track, state.BestiaryScroll, point, pressed: false, down);

    public void CollectFocus(HudFocusTargets targets, in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        CodexBestiaryLayout layout = new(modal);
        this.Rebuild(modal, state, world);
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            targets.Add(layout.FilterRect(f));
        }

        UiRowList rows = layout.Rows(state.BestiaryScroll);
        for (int i = state.BestiaryScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            targets.Add(row);
        }

        if (this.Chosen(state) is not { } chosen)
        {
            return;
        }

        CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(world, chosen);
        for (int i = 0; knows.Traits && i < chosen.PreferredBiomes.Count && i < CodexBestiaryLayout.HabitatRows; i++)
        {
            targets.Add(layout.HabitatRect(i));
        }

        int drops = knows.Drops ? world.Codex.View.GetUnlockedDrops(chosen.ArchetypeId).Length : 0;
        for (int d = 0; d < drops && d < CodexBestiaryLayout.Cells; d++)
        {
            targets.Add(layout.DropRect(d));
        }
    }

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private static ItemCellState DropState(in CodexFrame frame, uint itemId, in RectangleF cell) =>
        ItemCellState.OfStack(frame.World.Items.Rules, itemId) with { Hover = Over(cell, frame.Mouse) };

    private void DrawFacts(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame, CodexBestiaryLayout layout, MonsterDefinition monster)
    {
        BitmapFont font = frame.Font;
        CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(frame.World, monster);
        RectangleF facts = layout.Facts;
        CodexText.At(
            spriteBatch,
            font,
            knows.Seen ? GameText.MonsterName(monster.Id, monster.DisplayName) : GameText.Get("codex.unknown_entry"),
            facts.X,
            facts.Y,
            facts.Width,
            UiPalette.TextWarm,
            UiMetrics.TitleScale);
        CodexText.At(spriteBatch, font, _killsText.Format("codex.kills_label", new TextArg("count", knows.Kills)), facts.X, facts.Y + 28f, facts.Width, UiPalette.TextMuted);
        if (knows.Seen)
        {
            string level = !monster.HasLevelCap || monster.MaxLevel <= monster.MinLevel
                ? _levelText.Format("codex.level_unbounded", new TextArg("min", monster.MinLevel))
                : _levelText.Format("codex.level_range", new TextArg("min", monster.MinLevel), new TextArg("max", monster.MaxLevel));
            CodexText.At(spriteBatch, font, level, facts.X, facts.Y + 50f, facts.Width, UiPalette.TextPrimary);
        }

        if (knows.Traits)
        {
            string attributes = _attributesText.Format(
                "codex.monster_attributes",
                new TextArg("vit", (int)MathF.Round(monster.Stats.Hp)),
                new TextArg("atk", (int)MathF.Round(monster.Stats.Damage)),
                new TextArg("def", (int)MathF.Round(monster.Stats.Armor)));
            CodexText.At(spriteBatch, font, attributes, facts.X, facts.Y + 80f, facts.Width, UiPalette.TextPrimary);
        }
        else
        {
            CodexText.Wrapped(
                spriteBatch, font, _tierTwoText.Format("codex.tier2_locked", new TextArg("need", BestiaryTiers.ValuesKills)),
                facts.X, facts.Y + 80f, facts.Width, UiPalette.TextMuted);
        }

        float left = layout.Portrait.X;
        float width = frame.Layout.RightPane.Width - (UiMetrics.CardInset * 2f);
        CodexText.At(spriteBatch, font, GameText.Get("codex.places_header"), left, layout.HabitatCaptionY, width, UiPalette.TextWarm);
        if (!knows.Traits)
        {
            CodexText.At(spriteBatch, font, GameText.Get("codex.unknown_entry"), left, layout.HabitatRect(0).Y + 3f, width, UiPalette.TextMuted);
        }

        for (int i = 0; knows.Traits && i < monster.PreferredBiomes.Count && i < CodexBestiaryLayout.HabitatRows; i++)
        {
            BiomeKind biome = monster.PreferredBiomes[i];
            RectangleF row = layout.HabitatRect(i);
            bool known = CodexDiscovery.Biome(frame.World, biome);
            CodexText.Middle(
                spriteBatch,
                font,
                GameText.Get(CodexDiscovery.BiomeNameKey(frame.World, biome)),
                new RectangleF(row.X + 28f, row.Y, row.Width - 36f, row.Height),
                known ? UiPalette.TextPrimary : UiPalette.TextMuted);
        }

        CodexText.At(spriteBatch, font, GameText.Get("codex.drops_header"), left, layout.DropsCaptionY, width, UiPalette.TextWarm);
        float dropsY = layout.DropRect(0).Y;
        ReadOnlySpan<ushort> drops = frame.World.Codex.View.GetUnlockedDrops(monster.ArchetypeId);
        if (!knows.Drops)
        {
            CodexText.Wrapped(
                spriteBatch, font, _tierThreeText.Format("codex.tier3_locked", new TextArg("need", BestiaryTiers.DropsKills)),
                left, dropsY, width, UiPalette.TextMuted);
        }
        else if (drops.Length == 0)
        {
            CodexText.At(spriteBatch, font, GameText.Get("codex.drops_none"), left, dropsY, width, UiPalette.TextMuted);
        }

        for (int d = 0; knows.Drops && d < drops.Length && d < CodexBestiaryLayout.Cells; d++)
        {
            RectangleF cell = layout.DropRect(d);
            ItemCell.DrawText(spriteBatch, skin, frame.Fonts, in cell, DropState(frame, drops[d], cell));
        }
    }

    private void Rebuild(in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        _monsters.Clear();
        ReadOnlySpan<MonsterDefinition> all = world.Monsters.Current.Definitions;
        for (int i = 0; i < all.Length; i++)
        {
            if (Matches(all[i], state.BestiaryFilter))
            {
                _monsters.Add(all[i]);
            }
        }

        new CodexBestiaryLayout(modal).Fit(state.BestiaryScroll, _monsters.Count);
    }

    private static bool Matches(MonsterDefinition monster, CodexBestiaryFilter filter)
    {
        bool cavern = false;
        for (int b = 0; b < monster.PreferredBiomes.Count; b++)
        {
            cavern |= monster.PreferredBiomes[b] == BiomeKind.Cavern;
        }

        return filter switch
        {
            CodexBestiaryFilter.Overworld => !cavern && !monster.IsBoss,
            CodexBestiaryFilter.Cavern => cavern,
            CodexBestiaryFilter.Bosses => monster.IsBoss,
            CodexBestiaryFilter.All or _ => true,
        };
    }

    private MonsterDefinition? Chosen(CodexModalState state)
    {
        for (int i = 0; i < _monsters.Count; i++)
        {
            if (_monsters[i].ArchetypeId == state.SelectedMonsterArchetypeId)
            {
                return _monsters[i];
            }
        }

        return _monsters.Count > 0 ? _monsters[0] : null;
    }
}
