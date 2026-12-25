// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Fonts.Rendering;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The world atlas (ADR-079): the sixteen biomes, and of the chosen one who lives there.</summary>
internal sealed class CodexAtlasPage : ICodexPage
{
    private readonly List<MonsterDefinition> _natives = new(16);
    private readonly UiScrollBar _bar = new();
    private readonly CachedText _progressText = new();
    private int _shownBiome = -1;

    public void Prepare(in CodexFrame frame) => this.Rebuild(frame.Layout, frame.State, frame.World);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAtlasLayout layout = new(frame.Layout);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            RectangleF tile = layout.TileRect(i);
            UiRow.Draw(spriteBatch, skin, in tile, Over(tile, frame.Mouse), Selected(frame.State) == (BiomeKind)i);
            BiomeKind biome = (BiomeKind)i;
            ColorRgba color = MinimapPalette.GetBiomeColor(biome, frame.Art);
            if (!CodexDiscovery.Biome(frame.World, biome))
            {
                color = new ColorRgba((byte)(color.R / 4), (byte)(color.G / 4), (byte)(color.B / 4), 255);
            }

            skin.DrawFill(spriteBatch, new RectangleF(tile.X + 8f, tile.Y + 8f, tile.Width - 16f, 28f), color);
        }

        UiRowList rows = layout.Rows(frame.State.AtlasScroll);
        for (int i = frame.State.AtlasScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            UiRow.Draw(spriteBatch, skin, in row, CodexMonsterKnowledge.Of(frame.World, _natives[i]).Seen && Over(row, frame.Mouse));
        }

        _bar.Draw(spriteBatch, skin, layout.Track, frame.State.AtlasScroll, frame.Mouse);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexAtlasLayout layout = new(frame.Layout);
        BitmapFont font = frame.Font;
        RectangleF left = frame.Layout.LeftPane;
        int found = frame.World.IsLocalPlayerCreative ? CodexBiomeNames.Count : BitOperations.PopCount(frame.World.Codex.DiscoveredBiomeMask);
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
            bool known = CodexDiscovery.Biome(frame.World, biome);
            string name = GameText.Get(known ? CodexBiomeNames.Key(biome) : "codex.unknown_entry");
            RectangleF label = new(tile.X + 4f, tile.Y + 42f, tile.Width - 8f, tile.Height - 46f);
            bool cut = TwoLineText.Draw(spriteBatch, font, name, in label, known ? UiPalette.TextPrimary : UiPalette.TextMuted, centered: true);
            if (cut && Over(tile, frame.Mouse))
            {
                tip = name;
                anchor = tile;
            }
        }

        this.DrawChosen(spriteBatch, in frame, layout);
        if (tip is not null)
        {
            TextTip.Draw(spriteBatch, skin, font, tip, in anchor, frame.ViewportWidth, frame.ViewportHeight);
        }
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        CodexAtlasLayout layout = new(modal);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            if (layout.TileRect(i).Contains(point))
            {
                state.SelectedBiomeIndex = i;
                this.Rebuild(modal, state, world);
                return;
            }
        }

        this.Rebuild(modal, state, world);
        if (_bar.HandlePointer(layout.Track, state.AtlasScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Rows(state.AtlasScroll).TryHit(point, out int index) && CodexMonsterKnowledge.Of(world, _natives[index]).Seen)
        {
            state.ShowMonster(_natives[index].ArchetypeId);
        }
    }

    public void Scroll(int rows, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        this.Rebuild(layout, state, world);
        _ = state.AtlasScroll.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state) =>
        _ = _bar.HandlePointer(new CodexAtlasLayout(layout).Track, state.AtlasScroll, point, pressed: false, down);

    public void CollectFocus(HudFocusTargets targets, in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        CodexAtlasLayout layout = new(modal);
        this.Rebuild(modal, state, world);
        for (int i = 0; i < CodexBiomeNames.Count; i++)
        {
            targets.Add(layout.TileRect(i));
        }

        UiRowList rows = layout.Rows(state.AtlasScroll);
        for (int i = state.AtlasScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            if (CodexMonsterKnowledge.Of(world, _natives[i]).Seen)
            {
                targets.Add(row);
            }
        }
    }

    private static BiomeKind Selected(CodexModalState state) => (BiomeKind)Math.Clamp(state.SelectedBiomeIndex, 0, CodexBiomeNames.Count - 1);

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private void DrawChosen(SpriteBatch spriteBatch, in CodexFrame frame, CodexAtlasLayout layout)
    {
        BitmapFont font = frame.Font;
        BiomeKind biome = Selected(frame.State);
        bool known = CodexDiscovery.Biome(frame.World, biome);
        RectangleF pane = frame.Layout.RightPane;
        float x = pane.X + UiMetrics.CardInset;
        float width = pane.Width - (UiMetrics.CardInset * 2f);
        CodexText.At(spriteBatch, font, GameText.Get(known ? CodexBiomeNames.Key(biome) : "codex.unknown_entry"), x, pane.Y + 12f, width, UiPalette.TextWarm, UiMetrics.TitleScale);
        CodexText.At(spriteBatch, font, GameText.Get(known ? "codex.biome_explored" : "codex.biome_unexplored"), x, pane.Y + 40f, width, known ? UiPalette.SuccessText : UiPalette.TextMuted);
        CodexText.At(spriteBatch, font, GameText.Get("codex.biome_inhabitants"), x, pane.Y + 70f, width, UiPalette.TextWarm);

        UiRowList rows = layout.Rows(frame.State.AtlasScroll);
        for (int i = frame.State.AtlasScroll.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            MonsterDefinition native = _natives[i];
            CodexMonsterKnowledge knows = CodexMonsterKnowledge.Of(frame.World, native);
            CodexText.Middle(
                spriteBatch,
                font,
                knows.Seen ? GameText.MonsterName(native.Id, native.DisplayName) : GameText.Get("codex.unknown_entry"),
                new RectangleF(row.X + 10f, row.Y, row.Width - 66f, row.Height),
                knows.Seen ? UiPalette.TextPrimary : UiPalette.TextMuted);
            if (knows.Kills > 0U)
            {
                CodexText.Count(spriteBatch, font, knows.Kills, new RectangleF(row.X, row.Y, row.Width - 8f, row.Height), UiPalette.TextMuted);
            }
        }
    }

    private void Rebuild(in CodexModalLayout modal, CodexModalState state, IWorldReadModel world)
    {
        BiomeKind biome = Selected(state);
        if ((int)biome != _shownBiome)
        {
            // Another biome's list starts at its top.
            _shownBiome = (int)biome;
            _ = state.AtlasScroll.MoveTo(0);
        }

        _natives.Clear();
        ReadOnlySpan<MonsterDefinition> all = world.Monsters.Current.Definitions;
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

        new CodexAtlasLayout(modal).Fit(state.AtlasScroll, _natives.Count);
    }
}
