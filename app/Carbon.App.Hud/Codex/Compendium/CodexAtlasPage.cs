// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Hud.Common;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Codex.Compendium;

/// <summary>The world atlas (ADR-079): the sixteen biomes, and of the chosen one who lives there.</summary>
internal sealed class CodexAtlasPage : ICodexPage
{
    private readonly List<MonsterDefinition> _natives = new(16);
    private readonly UiScrollBar _bar = new();
    private readonly CachedText _progressText = new();
    private static readonly string[] s_aboutKeys = AboutKeys();
    private readonly CodexProse _prose = new();

    // What the prose was broken for.
    private (BiomeKind Biome, int Version, float Width, BitmapFont? Font) _broken;
    private int _shownBiome = -1;
    private readonly IWorldCombatView _combat;
    private readonly ICodexSession _codex;

    public CodexAtlasPage(IWorldCombatView combat, ICodexSession codex)
    {
        _combat = combat;
        _codex = codex;
    }

    public void Prepare(in CodexFrame frame)
    {
        this.Rebuild(frame.Layout, frame.State);
        this.Break(frame.Font, new CodexAtlasLayout(frame.Layout).Description.Width, Selected(frame.State));
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAtlasLayout layout = new(frame.Layout);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            RectangleF tile = layout.TileRect(i);
            UiRow.Draw(spriteBatch, skin, in tile, Over(tile, frame.Mouse), Selected(frame.State) == (BiomeKind)i);
        }

        CodexCellGrid natives = layout.Natives(frame.State.AtlasScroll);
        for (int c = 0; natives.TryGet(c, _natives.Count, out int index, out RectangleF cell); c++)
        {
            bool met = CodexMonsterKnowledge.Of(_combat, _codex, _natives[index]).Seen;
            CreatureCell.DrawSkin(spriteBatch, skin, in cell, _natives[index], met && Over(cell, frame.Mouse), chosen: false);
        }

        _bar.Draw(spriteBatch, skin, layout.Track, frame.State.AtlasScroll, frame.Mouse);
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexAtlasLayout layout = new(frame.Layout);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            BiomeKind biome = (BiomeKind)i;
            RectangleF picture = layout.PictureRect(i);
            CodexScenePainter.Draw(batch, frame.Art, CodexBiomeScenes.Of(biome), in picture, !CodexDiscovery.Biome(_combat, _codex, biome));
        }

        CodexCellGrid natives = layout.Natives(frame.State.AtlasScroll);
        for (int c = 0; frame.Art is { } art && natives.TryGet(c, _natives.Count, out int index, out RectangleF cell); c++)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, _natives[index]);
            CreatureCell.DrawFigure(batch, art, in study, in cell);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAtlasLayout layout = new(frame.Layout);
        BitmapFont font = frame.Font;
        RectangleF left = frame.Layout.LeftPane;
        int found = _combat.IsLocalPlayerCreative ? CodexBiomeNames.Count : BitOperations.PopCount(_codex.View.DiscoveredBiomeMask);
        CodexText.At(
            spriteBatch,
            font,
            _progressText.Format("codex.biomes_progress", new TextArg("count", found), new TextArg("total", CodexBiomeNames.Count)),
            left.X + UiMetrics.CardInset,
            left.Y + UiMetrics.CardInset,
            left.Width - (UiMetrics.CardInset * 2f),
            UiPalette.TextWarm);

        string? tip = null;
        RectangleF anchor = default;
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            BiomeKind biome = (BiomeKind)i;
            RectangleF tile = layout.TileRect(i);
            bool known = CodexDiscovery.Biome(_combat, _codex, biome);
            string name = GameText.Get(CodexDiscovery.BiomeNameKey(_combat, _codex, biome));
            float top = layout.PictureRect(i).Bottom + 2f;
            RectangleF label = new(tile.X + 2f, top, tile.Width - 4f, tile.Bottom - 2f - top);
            bool cut = TwoLineText.Draw(spriteBatch, font, name, in label, known ? UiPalette.TextPrimary : UiPalette.TextMuted, centered: true);
            if (cut && Over(tile, frame.Mouse))
            {
                tip = name;
                anchor = tile;
            }
        }

        this.DrawChosen(spriteBatch, in frame);
        RectangleF description = layout.Description;
        _prose.Draw(spriteBatch, font, in description, 0);
        CodexCellGrid natives = layout.Natives(frame.State.AtlasScroll);
        for (int c = 0; natives.TryGet(c, _natives.Count, out int index, out RectangleF cell); c++)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, _natives[index]);
            CreatureCell.DrawText(spriteBatch, font, in study, in cell);
            if (Over(cell, frame.Mouse))
            {
                tip = CreatureCell.Name(in study);
                anchor = cell;
            }
        }

        if (tip is not null)
        {
            TextTip.Draw(spriteBatch, skin, font, tip, in anchor, frame.ViewportWidth, frame.ViewportHeight);
        }
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexAtlasLayout layout = new(modal);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            if (layout.TileRect(i).Contains(point))
            {
                state.SelectedBiomeIndex = i;
                this.Rebuild(modal, state);
                return;
            }
        }

        this.Rebuild(modal, state);
        if (_bar.HandlePointer(layout.Track, state.AtlasScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Natives(state.AtlasScroll).TryHit(point, _natives.Count, out int index) && CodexMonsterKnowledge.Of(_combat, _codex,
            _natives[index]).Seen)
        {
            state.ShowMonster(_natives[index].ArchetypeId);
        }
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout layout, CodexModalState state)
    {
        this.Rebuild(layout, state);
        _ = state.AtlasScroll.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state) =>
        _ = _bar.HandlePointer(new CodexAtlasLayout(layout).Track, state.AtlasScroll, point, pressed: false, down);

    public void CollectFocus(FocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexAtlasLayout layout = new(modal);
        this.Rebuild(modal, state);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            targets.Add(layout.TileRect(i));
        }

        CodexCellGrid natives = layout.Natives(state.AtlasScroll);
        for (int c = 0; natives.TryGet(c, _natives.Count, out int index, out RectangleF cell); c++)
        {
            if (CodexMonsterKnowledge.Of(_combat, _codex, _natives[index]).Seen)
            {
                targets.Add(cell);
            }
        }
    }

    private static BiomeKind Selected(CodexModalState state) => (BiomeKind)Math.Clamp(state.SelectedBiomeIndex, 0, CodexBiomeNames.Count - 1);

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private void DrawChosen(SpriteBatch spriteBatch, in CodexFrame frame)
    {
        BitmapFont font = frame.Font;
        CodexAtlasLayout layout = new(frame.Layout);
        BiomeKind biome = Selected(frame.State);
        bool known = CodexDiscovery.Biome(_combat, _codex, biome);
        RectangleF pane = frame.Layout.RightPane;
        float x = pane.X + UiMetrics.CardInset;
        float width = pane.Width - (UiMetrics.CardInset * 2f);
        CodexText.At(spriteBatch, font, GameText.Get(CodexDiscovery.BiomeNameKey(_combat, _codex, biome)), x, pane.Y + 12f, width,
            UiPalette.TextWarm, UiMetrics.TitleScale);
        CodexText.At(spriteBatch, font, GameText.Get(known ? "codex.biome_explored" : "codex.biome_unexplored"), x, pane.Y + 40f, width, known ? UiPalette.SuccessText : UiPalette.TextMuted);
        CodexText.At(spriteBatch, font, GameText.Get("codex.biome_inhabitants"), x, layout.NativesBounds.Y - 24f, width, UiPalette.TextWarm);
    }

    // Breaks the land's words into lines, once for a land, a language, a width and a font.
    private void Break(BitmapFont font, float width, BiomeKind biome)
    {
        (BiomeKind, int, float, BitmapFont) wanted = (biome, GameText.Current.Version, width, font);
        if (_broken != wanted)
        {
            _broken = wanted;
            _prose.Clear();
            _prose.Add(font, GameText.Get(s_aboutKeys[(int)biome]), width);
        }
    }

    private static string[] AboutKeys()
    {
        string[] keys = new string[CodexBiomeNames.Count];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = AboutKey((BiomeKind)i);
        }

        return keys;
    }

    /// <summary>Gets the text key of what a land is like.</summary>
    internal static string AboutKey(BiomeKind biome) => "codex_biome." + GameText.ToSnakeCase(biome.ToString());

    private void Rebuild(in CodexModalLayout modal, CodexModalState state)
    {
        BiomeKind biome = Selected(state);
        if ((int)biome != _shownBiome)
        {
            // Another biome's list starts at its top.
            _shownBiome = (int)biome;
            _ = state.AtlasScroll.MoveTo(0);
        }

        _natives.Clear();
        ReadOnlySpan<MonsterDefinition> all = _combat.Monsters.Current.Definitions;
        for (int i = 0; i < all.Length; i++)
        {
            for (int b = 0; b < all[i].PreferredBiomes.Count; b++)
            {
                if (all[i].PreferredBiomes[b] == biome)
                {
                    _natives.Add(all[i]);
                    break;
                }
            }
        }

        new CodexAtlasLayout(modal).Natives(state.AtlasScroll).Fit(_natives.Count);
    }
}
