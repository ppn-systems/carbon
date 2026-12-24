// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// World Atlas tab page of <see cref="CodexModalWidget"/>: 16-biome grid, discovery progress,
/// and native monster list (ADR-079, SRP).
/// </summary>
internal sealed class CodexAtlasPage
{
    public const int TotalBiomes = 16;

    private static readonly string[] s_biomeKeys = BuildBiomeKeys();

    private readonly List<MonsterDefinition> _biomeNativeMonsters = new(16);
    private readonly CachedText _progressText = new();

    public static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        Vector2? mouse)
    {
        for (int i = 0; i < TotalBiomes; i++)
        {
            RectangleF cell = layout.GetBiomeCellRect(i);
            bool selected = state.SelectedBiomeIndex == i;
            bool hover = mouse.HasValue && cell.Contains(mouse.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in cell, empty: false, hover, selected ? UiPalette.Ember : default);
        }
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        in CodexModalLayout layout,
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative)
    {
        float s = layout.Scale;
        for (int i = 0; i < TotalBiomes; i++)
        {
            BiomeKind biome = (BiomeKind)i;
            RectangleF cell = layout.GetBiomeCellRect(i);
            bool discovered = isCreative || codex.IsBiomeDiscovered(biome);
            RectangleF swatch = new(cell.X + MathF.Round(8f * s), cell.Y + MathF.Round(8f * s), cell.Width - MathF.Round(16f * s), MathF.Round(28f * s));
            ColorRgba col = MinimapPalette.GetBiomeColor(biome, art);
            if (!discovered)
            {
                col = new ColorRgba((byte)(col.R / 4), (byte)(col.G / 4), (byte)(col.B / 4), 255);
            }

            batch.FillRectangle(in swatch, col);
            batch.DrawRectangle(in swatch, UiPalette.Hairline, 1f);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        bool isCreative,
        Vector2? mouse,
        int viewportWidth,
        int viewportHeight)
    {
        float s = layout.Scale;
        ColorRgba outline = UiPalette.TextOutline;
        int foundB = isCreative ? TotalBiomes : BitOperations.PopCount(codex.DiscoveredBiomeMask);
        spriteBatch.DrawOutlinedString(font, _progressText.Format("codex.biomes_progress", new TextArg("count", foundB), new TextArg("total", TotalBiomes)), new Vector2(layout.LeftPane.X + MathF.Round(12f * s), layout.LeftPane.Y + MathF.Round(12f * s)), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);

        string? tip = null;
        RectangleF tipAnchor = default;
        for (int i = 0; i < TotalBiomes; i++)
        {
            BiomeKind b = (BiomeKind)i;
            RectangleF cell = layout.GetBiomeCellRect(i);
            bool discovered = isCreative || codex.IsBiomeDiscovered(b);
            string bLabel = discovered ? GameText.Get(s_biomeKeys[i]) : GameText.Get("codex.unknown_entry");
            RectangleF labelBox = new(cell.X + 4f, cell.Y + MathF.Round(42f * s), cell.Width - 8f, MathF.Round(36f * s));
            bool cut = TwoLineText.Draw(spriteBatch, font, bLabel, in labelBox, discovered ? UiPalette.TextPrimary : UiPalette.TextMuted, centered: true);
            if (cut && mouse is { } point && cell.Contains(point))
            {
                tip = bLabel;
                tipAnchor = cell;
            }
        }

        BiomeKind selBiome = (BiomeKind)Math.Clamp(state.SelectedBiomeIndex, 0, TotalBiomes - 1);
        bool selDisc = isCreative || codex.IsBiomeDiscovered(selBiome);
        float rx = layout.RightPane.X + MathF.Round(16f * s);
        float ry = layout.RightPane.Y + MathF.Round(18f * s);
        spriteBatch.DrawOutlinedString(font, GameText.Get(s_biomeKeys[(int)selBiome]), new Vector2(rx, ry), UiPalette.TextWarm, outline, 1, UiMetrics.TitleScale);
        spriteBatch.DrawOutlinedString(font, GameText.Get(selDisc ? "codex.biome_explored" : "codex.biome_unexplored"), new Vector2(rx, ry + MathF.Round(28f * s)), selDisc ? UiPalette.SuccessText : UiPalette.TextMuted, outline, 1, UiMetrics.BodyScale);

        this.RebuildBiomeNativeMonsters(world, selBiome);
        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.biome_inhabitants"), new Vector2(rx, ry + MathF.Round(68f * s)), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);
        for (int m = 0; m < _biomeNativeMonsters.Count && m < 8; m++)
        {
            MonsterDefinition nat = _biomeNativeMonsters[m];
            bool mDisc = isCreative || codex.GetKillCount(nat.ArchetypeId) > 0U;
            spriteBatch.DrawOutlinedString(font, mDisc ? GameText.MonsterName(nat.Id, nat.DisplayName) : GameText.Get("codex.unknown_entry"), new Vector2(rx, ry + MathF.Round((96f + (m * 24f)) * s)), mDisc ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, 1, UiMetrics.BodyScale);
        }

        if (tip is not null)
        {
            TwoLineText.DrawTip(spriteBatch, skin, font, tip, in tipAnchor, viewportWidth, viewportHeight);
        }
    }

    public static void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state)
    {
        for (int i = 0; i < TotalBiomes; i++)
        {
            if (layout.GetBiomeCellRect(i).Contains(mousePos))
            {
                state.SelectedBiomeIndex = i;
                return;
            }
        }
    }

    private static string[] BuildBiomeKeys()
    {
        string[] keys = new string[TotalBiomes];
        for (int i = 0; i < TotalBiomes; i++)
        {
            keys[i] = GameText.BiomeKey((BiomeKind)i);
        }

        return keys;
    }

    private void RebuildBiomeNativeMonsters(IWorldReadModel world, BiomeKind biome)
    {
        _biomeNativeMonsters.Clear();
        ReadOnlySpan<MonsterDefinition> defs = world.Monsters.Current.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == biome)
                {
                    _biomeNativeMonsters.Add(def);
                    break;
                }
            }
        }
    }
}
