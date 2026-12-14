// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// Bestiary tab page of <see cref="CodexModalWidget"/>: filterable monster list, live portrait rig,
/// and 3-tier knowledge progression (ADR-079, SRP).
/// </summary>
internal sealed class CodexBestiaryPage
{
    private const int TierTwoKillsThreshold = 5;
    private const int TierThreeKillsThreshold = 10;

    private readonly List<MonsterDefinition> _filteredMonsters = new(64);

    public void Prepare(IWorldReadModel world, CodexModalState state) =>
        this.RebuildFilteredMonsters(world, state.BestiaryFilter);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        Vector2? mouse)
    {
        for (int f = 0; f < 4; f++)
        {
            RectangleF chip = layout.GetFilterChipRect(f);
            bool active = (int)state.BestiaryFilter == f;
            bool hover = mouse.HasValue && chip.Contains(mouse.Value);
            skin.DrawButton(spriteBatch, in chip, active ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), active ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        MonsterDefinition? selectedMon = this.ResolveSelectedMonster(state);
        for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && state.BestiaryScrollRow + i < _filteredMonsters.Count; i++)
        {
            MonsterDefinition def = _filteredMonsters[state.BestiaryScrollRow + i];
            RectangleF row = layout.GetBestiaryRowRect(i);
            bool selected = def.ArchetypeId == selectedMon?.ArchetypeId;
            bool hover = mouse.HasValue && row.Contains(mouse.Value);
            skin.DrawInset(spriteBatch, in row, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        in CodexModalLayout layout,
        CodexModalState state,
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative,
        float animTime)
    {
        float s = layout.Scale;
        if (_filteredMonsters.Count > CodexModalLayout.BestiaryVisibleRows)
        {
            RectangleF track = layout.GetBestiaryScrollbarTrack();
            RectangleF thumb = CodexModalLayout.ComputeScrollbarThumb(in track, state.BestiaryScrollRow, CodexModalLayout.BestiaryVisibleRows, _filteredMonsters.Count);
            batch.FillRectangle(in track, new ColorRgba(12, 16, 24, 210));
            batch.FillRectangle(in thumb, new ColorRgba(148, 163, 184, 220));
        }

        MonsterDefinition? mon = this.ResolveSelectedMonster(state);
        if (mon is null || art is null || !art.TryGetMonster(mon.ArchetypeId, out CompiledVectorRig? monRig) || monRig is null)
        {
            return;
        }

        uint kills = codex.GetKillCount(mon.ArchetypeId);
        bool discovered = isCreative || kills > 0U;
        RectangleF box = new(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(16f * s), MathF.Round(110f * s), MathF.Round(110f * s));
        batch.FillRectangle(in box, new ColorRgba(10, 14, 22, 220));
        batch.DrawRectangle(in box, UiPalette.BorderSubtle, 1f);
        ColorRgba sil = new(20, 24, 30, 255);
        CharacterPalette palette = discovered ? CharacterPalette.Default : new CharacterPalette(sil, sil, sil, sil, sil, 0, 0);
        VectorRigRenderer.DrawPortraitRig(
            batch,
            monRig,
            new Vector2(box.X + (box.Width * 0.5f), box.Y + (box.Height * 0.54f)),
            MathF.Round(84f * s),
            Direction8.South,
            "idle",
            discovered ? animTime : 0f,
            palette: palette,
            art: art);

        bool tier3 = isCreative || kills >= TierThreeKillsThreshold || (mon.IsBoss && kills >= 1U);
        if (!tier3)
        {
            return;
        }

        ReadOnlySpan<ushort> drops = codex.GetUnlockedDrops(mon.ArchetypeId);
        float dropY = layout.RightPane.Y + MathF.Round(346f * s);
        float dropX = layout.RightPane.X + MathF.Round(16f * s);
        for (int d = 0; d < drops.Length && d < 8; d++)
        {
            RectangleF dCell = new(dropX + (d * MathF.Round(42f * s)), dropY, MathF.Round(36f * s), MathF.Round(36f * s));
            batch.FillRectangle(in dCell, UiPalette.SlotFill);
            batch.DrawRectangle(in dCell, UiPalette.BorderSubtle, 1f);
            if (art.TryGetItem(drops[d], out CompiledItemVectorArt? dropArt) && dropArt is not null)
            {
                VectorRigRenderer.DrawItemIcon(batch, dropArt, new Vector2(dCell.X + (dCell.Width * 0.5f), dCell.Y + (dCell.Height * 0.5f)), MathF.Round(24f * s));
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        CodexView codex,
        bool isCreative)
    {
        float s = layout.Scale;
        ColorRgba outline = new(8, 10, 16, 255);

        for (int f = 0; f < 4; f++)
        {
            string fKey = f switch
            {
                0 => "codex.filter.all",
                1 => "codex.filter.overworld",
                2 => "codex.filter.cavern",
                _ => "codex.filter.bosses",
            };
            RectangleF chip = layout.GetFilterChipRect(f);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(fKey), in chip, chip.Width - 6f, (int)state.BestiaryFilter == f ? UiPalette.TextWarm : UiPalette.TextMuted, outline, 0.80f);
        }

        for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && state.BestiaryScrollRow + i < _filteredMonsters.Count; i++)
        {
            MonsterDefinition def = _filteredMonsters[state.BestiaryScrollRow + i];
            uint kills = codex.GetKillCount(def.ArchetypeId);
            bool discovered = isCreative || kills > 0U;
            string monName = GameText.MonsterName(def.Id, def.DisplayName);
            string label = discovered
                ? $"{monName} ({kills})"
                : GameText.Get("codex.unknown_entry");
            RectangleF row = layout.GetBestiaryRowRect(i);
            ColorRgba col = discovered ? (def.IsBoss ? new ColorRgba(251, 191, 36, 255) : UiPalette.TextPrimary) : UiPalette.TextMuted;
            spriteBatch.DrawOutlinedString(font, label, new Vector2(row.X + MathF.Round(10f * s), row.Y + MathF.Round(8f * s)), col, outline, 1, 0.88f);
        }

        MonsterDefinition? mon = this.ResolveSelectedMonster(state);
        if (mon is null)
        {
            return;
        }

        uint monKills = codex.GetKillCount(mon.ArchetypeId);
        bool tier1 = isCreative || monKills >= 1U;
        bool tier2 = isCreative || monKills >= TierTwoKillsThreshold || (mon.IsBoss && monKills >= 1U);
        bool tier3 = isCreative || monKills >= TierThreeKillsThreshold || (mon.IsBoss && monKills >= 1U);

        float tx = layout.RightPane.X + MathF.Round(140f * s);
        float ty = layout.RightPane.Y + MathF.Round(20f * s);
        spriteBatch.DrawOutlinedString(font, tier1 ? GameText.MonsterName(mon.Id, mon.DisplayName) : GameText.Get("codex.unknown_entry"), new Vector2(tx, ty), UiPalette.TextWarm, outline, 1, 1.05f);
        spriteBatch.DrawOutlinedString(font, GameText.Format("codex.kills_label", new TextArg("count", monKills)), new Vector2(tx, ty + MathF.Round(26f * s)), UiPalette.TextMuted, outline, 1, 0.90f);

        if (tier1)
        {
            string levelText = mon.MaxLevel >= 100 || mon.MaxLevel <= mon.MinLevel
                ? GameText.Format("codex.level_unbounded", new TextArg("min", mon.MinLevel))
                : GameText.Format("codex.level_range", new TextArg("min", mon.MinLevel), new TextArg("max", mon.MaxLevel));
            spriteBatch.DrawOutlinedString(font, levelText, new Vector2(tx, ty + MathF.Round(48f * s)), UiPalette.TextPrimary, outline, 1, 0.88f);
        }

        float bodyX = layout.RightPane.X + MathF.Round(16f * s);
        float bodyY = layout.RightPane.Y + MathF.Round(144f * s);
        if (tier2)
        {
            string attrText = GameText.Format(
                "codex.monster_attributes",
                new TextArg("vit", (int)MathF.Round(mon.Stats.Hp)),
                new TextArg("atk", (int)MathF.Round(mon.Stats.Damage)),
                new TextArg("def", (int)MathF.Round(mon.Stats.Armor)));
            spriteBatch.DrawOutlinedString(font, attrText, new Vector2(bodyX, bodyY), UiPalette.TextPrimary, outline, 1, 0.90f);

            if (mon.PreferredBiomes.Count > 0)
            {
                string biomeName = GameText.Get(GameText.BiomeKey(mon.PreferredBiomes[0]));
                spriteBatch.DrawOutlinedString(font, GameText.Format("codex.habitat", new TextArg("biome", biomeName)), new Vector2(bodyX, bodyY + MathF.Round(26f * s)), UiPalette.TextMuted, outline, 1, 0.88f);
            }
        }
        else
        {
            spriteBatch.DrawOutlinedString(font, GameText.Format("codex.tier2_locked", new TextArg("need", TierTwoKillsThreshold)), new Vector2(bodyX, bodyY), UiPalette.TextMuted, outline, 1, 0.88f);
        }

        float dropHdrY = layout.RightPane.Y + MathF.Round(318f * s);
        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.drops_header"), new Vector2(bodyX, dropHdrY), UiPalette.TextWarm, outline, 1, 0.92f);
        if (!tier3)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Format("codex.tier3_locked", new TextArg("need", TierThreeKillsThreshold)), new Vector2(bodyX, dropHdrY + MathF.Round(28f * s)), UiPalette.TextMuted, outline, 1, 0.86f);
        }
        else if (codex.GetUnlockedDrops(mon.ArchetypeId).Length == 0)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("codex.drops_none"), new Vector2(bodyX, dropHdrY + MathF.Round(28f * s)), UiPalette.TextMuted, outline, 1, 0.86f);
        }
    }

    public void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        for (int f = 0; f < 4; f++)
        {
            if (layout.GetFilterChipRect(f).Contains(mousePos))
            {
                state.BestiaryFilter = (CodexBestiaryFilter)f;
                state.BestiaryScrollRow = 0;
                this.RebuildFilteredMonsters(world, state.BestiaryFilter);
                state.SelectedMonsterArchetypeId = _filteredMonsters.Count > 0 ? _filteredMonsters[0].ArchetypeId : (ushort)0;
                return;
            }
        }

        this.RebuildFilteredMonsters(world, state.BestiaryFilter);
        if (_filteredMonsters.Count > CodexModalLayout.BestiaryVisibleRows)
        {
            RectangleF track = layout.GetBestiaryScrollbarTrack();
            if (track.Contains(mousePos))
            {
                int maxScroll = _filteredMonsters.Count - CodexModalLayout.BestiaryVisibleRows;
                float t = Math.Clamp((mousePos.Y - track.Y) / MathF.Max(1f, track.Height), 0f, 1f);
                state.BestiaryScrollRow = (int)MathF.Round(t * maxScroll);
                return;
            }
        }

        int start = state.BestiaryScrollRow;
        for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && start + i < _filteredMonsters.Count; i++)
        {
            if (layout.GetBestiaryRowRect(i).Contains(mousePos))
            {
                state.SelectedMonsterArchetypeId = _filteredMonsters[start + i].ArchetypeId;
                return;
            }
        }

        MonsterDefinition? mon = this.ResolveSelectedMonster(state);
        if (mon is not null)
        {
            CodexView codex = world.Codex;
            uint kills = codex.GetKillCount(mon.ArchetypeId);
            bool tier3 = world.IsLocalPlayerCreative || kills >= TierThreeKillsThreshold || (mon.IsBoss && kills >= 1U);
            if (tier3)
            {
                float s = layout.Scale;
                ReadOnlySpan<ushort> drops = codex.GetUnlockedDrops(mon.ArchetypeId);
                float dropY = layout.RightPane.Y + MathF.Round(346f * s);
                float dropX = layout.RightPane.X + MathF.Round(16f * s);
                for (int d = 0; d < drops.Length && d < 8; d++)
                {
                    RectangleF dCell = new(dropX + (d * MathF.Round(42f * s)), dropY, MathF.Round(36f * s), MathF.Round(36f * s));
                    if (dCell.Contains(mousePos))
                    {
                        state.ActiveTab = CodexModalTab.Compendium;
                        state.CompendiumFilter = CodexCompendiumFilter.All;
                        state.SelectedCompendiumItemId = drops[d];
                        return;
                    }
                }
            }
        }
    }

    public bool HandleScroll(int step, CodexModalState state, IWorldReadModel world)
    {
        this.RebuildFilteredMonsters(world, state.BestiaryFilter);
        int maxBestiary = Math.Max(0, _filteredMonsters.Count - CodexModalLayout.BestiaryVisibleRows);
        state.BestiaryScrollRow = Math.Clamp(state.BestiaryScrollRow + step, 0, maxBestiary);
        return true;
    }

    private void RebuildFilteredMonsters(IWorldReadModel world, CodexBestiaryFilter filter)
    {
        _filteredMonsters.Clear();
        ReadOnlySpan<MonsterDefinition> defs = world.Monsters.Current.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            bool isCavern = false;
            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == BiomeKind.Cavern)
                {
                    isCavern = true;
                    break;
                }
            }

            bool match = filter switch
            {
                CodexBestiaryFilter.All => true,
                CodexBestiaryFilter.Overworld => !isCavern && !def.IsBoss,
                CodexBestiaryFilter.Cavern => isCavern,
                CodexBestiaryFilter.Bosses => def.IsBoss,
                _ => true,
            };

            if (match)
            {
                _filteredMonsters.Add(def);
            }
        }
    }

    private MonsterDefinition? ResolveSelectedMonster(CodexModalState state)
    {
        for (int i = 0; i < _filteredMonsters.Count; i++)
        {
            if (_filteredMonsters[i].ArchetypeId == state.SelectedMonsterArchetypeId)
            {
                return _filteredMonsters[i];
            }
        }

        return _filteredMonsters.Count > 0 ? _filteredMonsters[0] : null;
    }
}
