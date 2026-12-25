// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Batching;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The character's skills window: a 2-column grid showing all skills for the
/// character's race, rank evolution tiers, scroll unlock state, and the 9-slot active bar assignment strip (ADR-048).
/// </summary>
internal sealed class ClassSkillsModalWidget
{
    private static readonly string[] s_slotNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    private readonly SkillTabs _tabs = new();
    private readonly ushort[] _equippedSlots = new ushort[HudBarLayout.SkillBarSlotCount];
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly CachedLabel<(string Name, byte Rank, int Seconds, int Language)> _training = new();
    private readonly CachedText[] _rankLines = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedLabel<(ulong Power, int Language)>[] _notes = CachedLabel<(ulong Power, int Language)>.Rows(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedLabel<int>[] _remaining = CachedLabel<int>.Rows(ClassSkillsLayout.MaxRenderedCards);
    private readonly SkillTooltipBuilder _tooltip = new();

    private ushort _selectedSkillForBar;

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    /// <summary>Whether <paramref name="mousePos"/> is on the frame's close cross.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale).Contains(mousePos);
    }

    /// <summary>Whether the next rank of <paramref name="skill"/> asks for more power than the character has.</summary>
    internal static bool LacksPower(IWorldCombatView world, SkillDefinition skill, byte rank) =>
        !world.IsLocalPlayerCreative && rank < skill.MaxRank && world.Progression?.Current is { } cfg &&
        cfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong power, out _, out _, out _, out _) &&
        world.LocalPlayerPower < power;

    public bool TryHitTestBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout).Contains(mousePos);
    }

    /// <summary>Switches between the Active and Passive skill tabs when one of the two tab headers is clicked.</summary>
    public bool TrySwitchTab(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return _tabs.TrySwitch(mousePos, in layout);
    }

    /// <summary>
    /// Handles clicks on skill cards (selecting a learned skill) or on the 9 bottom active bar slots (equipping/clearing) (ADR-048).
    /// </summary>
    public bool TryHandleBarAssignmentClick(
        IWorldCombatView world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        bool isRightClick,
        out byte assignSlotIndex,
        out ushort assignSkillId)
    {
        assignSlotIndex = 0;
        assignSkillId = 0;
        if (_tabs.ShowPassives)
        {
            return false;
        }

        _tabs.Populate(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);

        if (!isRightClick)
        {
            for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
            {
                if (ClassSkillsLayout.GetCardRect(in layout, i).Contains(mousePos) && world.GetSkillRank(_tabs.Shown[i].Id) > 0)
                {
                    _selectedSkillForBar = _tabs.Shown[i].Id;
                    return false;
                }
            }
        }

        for (int s = 0; s < HudBarLayout.SkillBarSlotCount; s++)
        {
            RectangleF barRect = ClassSkillsLayout.GetBarSlotRect(in layout, s);
            if (!barRect.Contains(mousePos))
            {
                continue;
            }

            if (isRightClick)
            {
                assignSlotIndex = (byte)s;
                assignSkillId = 0;
                return _equippedSlots[s] != 0;
            }

            ushort chosen = this.ResolveSelectedSkill(world);
            if (chosen == 0)
            {
                return false;
            }

            assignSlotIndex = (byte)s;
            assignSkillId = _equippedSlots[s] == chosen ? (ushort)0 : chosen;
            return true;
        }

        return false;
    }

    /// <summary>Lists everything of the window that the keyboard reaches.</summary>
    public static void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
        for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            targets.Add(ClassSkillsLayout.GetCardRect(in layout, i));
        }

        for (int slot = 0; slot < HudBarLayout.SkillBarSlotCount; slot++)
        {
            targets.Add(ClassSkillsLayout.GetBarSlotRect(in layout, slot));
        }

        targets.Add(PlayerModalTabs.GetBackToInventoryButtonRect(in layout));
        targets.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale));
    }

    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(f.ViewportWidth, f.ViewportHeight);
        _tabs.Populate(f.World);
        f.World.CopyEquippedSkillSlots(_equippedSlots);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawSkin(in f, in layout, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        this.DrawGeometry(f.Geometry, f.World, in layout);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(f.SpriteBatch, f.Fonts, f.World, in layout);
        f.SpriteBatch.End();

        _tooltip.Fonts = f.Fonts;
        f.Geometry.Begin(f.ScreenProj);
        _tooltip.DrawGeometry(f.Geometry, f.World, _tabs.All, _tabs.Shown, _equippedSlots, _tabs.ShowPassives, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _tooltip.DrawText(f.SpriteBatch, f.Fonts, f.World, _tabs.All, _tabs.Shown, _equippedSlots, _tabs.ShowPassives, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();
    }

    private void DrawSkin(in HudWindowFrame f, in PlayerModalLayout layout, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        ushort selected = _tabs.ShowPassives ? (ushort)0 : this.ResolveSelectedSkill(f.World);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, layout.Scale);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, f.Mouse, pointerDown), layout.Scale);
        PlayerModalTabs.DrawBackToInventorySkin(spriteBatch, skin, in layout, f.Mouse, pointerDown);
        _tabs.DrawSkin(spriteBatch, skin, in layout, f.AnimTime, f.ReduceMotion);

        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            bool learned = f.World.GetSkillRank(skill.Id) > 0;
            bool isSelected = learned && skill.Id == selected;
            RectangleF card = ClassSkillsLayout.GetCardRect(in layout, i);
            bool hover = learned && !_tabs.ShowPassives && f.Mouse is { } at && card.Contains(at);
            UiRow.Draw(spriteBatch, skin, in card, hover, isSelected);
            if (!isSelected && f.World.LocalTrainingSkillId == skill.Id)
            {
                skin.DrawEdge(spriteBatch, in card, UiSide.Left, UiRow.ChosenBarWidth, UiPalette.GaugeFill);
            }

            RectangleF socket = ClassSkillsLayout.GetIconSocketRect(in layout, i);
            UiRow.Draw(spriteBatch, skin, in socket, hover: false);
        }

        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in strip);
        if (!_tabs.ShowPassives)
        {
            for (int b = 0; b < HudBarLayout.SkillBarSlotCount; b++)
            {
                RectangleF slot = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                UiRow.Draw(spriteBatch, skin, in slot, f.Mouse is { } at && slot.Contains(at));
            }
        }
    }

    private void DrawGeometry(GeometryBatch batch, IWorldCombatView world, in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, s);
        PlayerModalTabs.DrawBackToInventoryGeometry(batch, in layout);

        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF socket = ClassSkillsLayout.GetIconSocketRect(in layout, i);
            Vector2 center = new(socket.X + (socket.Width * 0.5f), socket.Y + (socket.Height * 0.5f));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier, s);
            if (rank == 0)
            {
                float mark = MathF.Round(13f * s);
                UiGlyphs.DrawLocked(batch, new RectangleF(socket.Right - mark, socket.Bottom - mark, mark, mark));
            }
        }

        if (_tabs.ShowPassives)
        {
            return;
        }

        for (int b = 0; b < HudBarLayout.SkillBarSlotCount; b++)
        {
            ushort equipped = _equippedSlots[b];
            if (equipped == 0 || !SkillTooltipBuilder.TryFindSkill(_tabs.All, equipped, out SkillDefinition? skill))
            {
                continue;
            }

            byte rank = world.GetSkillRank(equipped);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF slot = ClassSkillsLayout.GetBarSlotRect(in layout, b);
            Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier);
        }
    }

    private void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world, in PlayerModalLayout layout)
    {
        BitmapFont font = fonts.Ui;
        ColorRgba black = UiPalette.TextOutline;
        float s = layout.Scale;
        _tabs.DrawText(spriteBatch, font, in layout);

        float titleWidth = MathF.Round(150f * s);
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("hud.skills.title"), layout.ContentX, layout.Oy, titleWidth, s);
        this.DrawTrainingHeader(spriteBatch, font, world, in layout, layout.ContentX + titleWidth);
        PlayerModalTabs.DrawBackToInventoryText(spriteBatch, font, in layout);

        for (int i = 0; i < _tabs.Shown.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _tabs.Shown[i];
            byte rank = world.GetSkillRank(skill.Id);
            RectangleF text = ClassSkillsLayout.GetCardTextRect(in layout, i);
            (string note, ColorRgba noteColor) = this.Note(world, skill, rank, i);
            float noteWidth = note.Length > 0 ? font.MeasureString(note, scale: UiMetrics.CaptionScale).Width : 0f;
            if (note.Length > 0)
            {
                spriteBatch.DrawOutlinedString(font, note, new Vector2(text.Right - noteWidth, text.Y + 8f), noteColor, black, 1, UiMetrics.CaptionScale);
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                _rankLines[i].Format(
                    "hud.skills.rank_line",
                    new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                    new TextArg("rank", rank),
                    new TextArg("max", skill.MaxRank)),
                new Vector2(text.X, text.Y + 6f),
                text.Width - noteWidth - UiMetrics.Space2,
                rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                UiMetrics.BodyScale);

            // The hover card says the whole of it.
            _ = TwoLineText.Draw(
                spriteBatch,
                font,
                _skillSummaries.Text(skill.Code, skill.Summary),
                new RectangleF(text.X, text.Y + 26f, text.Width, 32f),
                UiPalette.TextMuted);
        }

        this.DrawStripText(spriteBatch, fonts, in layout);
    }

    private void DrawTrainingHeader(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in PlayerModalLayout layout, float left)
    {
        if (world.LocalTrainingSkillId == 0 || !world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? skill))
        {
            return;
        }

        string name = _skillNames.Text(skill.Code, skill.DisplayName);
        string text = _training.Get((name, world.LocalTrainingTargetRank, RemainingSeconds(world), GameText.Current.Version), static k => GameText.Format(
            "hud.skills.training_header",
            new TextArg("name", k.Name),
            new TextArg("rank", k.Rank),
            new TextArg("time", PowerNumberFormatter.FormatDuration(k.Seconds))));
        float right = PlayerModalTabs.GetBackToInventoryButtonRect(in layout).X - UiMetrics.Space3;
        float width = font.MeasureString(text, scale: UiMetrics.BodyScale).Width;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            text,
            new Vector2(MathF.Max(left, right - width), layout.Oy + MathF.Round(13f * layout.Scale)),
            right - left,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    private void DrawStripText(SpriteBatch spriteBatch, GameFontSet fonts, in PlayerModalLayout layout)
    {
        BitmapFont font = fonts.Ui;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        float left = strip.X + UiMetrics.Space3;
        float width = _tabs.ShowPassives
            ? strip.Width - (UiMetrics.Space3 * 2f)
            : ClassSkillsLayout.GetBarSlotRect(in layout, 0).X - left - UiMetrics.Space2;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            GameText.Get(_tabs.ShowPassives ? "hud.skills.passive_bar" : "hud.skills.active_bar"),
            new Vector2(left, strip.Y + MathF.Round(strip.Height * 0.5f) - 9f),
            width,
            UiPalette.TextPrimary,
            black,
            UiMetrics.BodyScale);

        if (_tabs.ShowPassives)
        {
            return;
        }

        for (int b = 0; b < HudBarLayout.SkillBarSlotCount; b++)
        {
            RectangleF slot = ClassSkillsLayout.GetBarSlotRect(in layout, b);
            spriteBatch.DrawOutlinedString(
                fonts.Numeric,
                s_slotNumbers[b],
                new Vector2(slot.X + 4f, slot.Y + 2f),
                _equippedSlots[b] != 0 ? UiPalette.TextWarm : UiPalette.TextMuted,
                black,
                1,
                UiMetrics.CaptionScale);
        }
    }

    // What stands at the right of a card's name: the one place the next rank's requirement is said.
    private (string Text, ColorRgba Color) Note(IWorldCombatView world, SkillDefinition skill, byte rank, int row)
    {
        if (world.LocalTrainingSkillId == skill.Id)
        {
            return (_remaining[row].Get(RemainingSeconds(world), static s => PowerNumberFormatter.FormatDuration(s)), UiPalette.TextWarm);
        }

        if (rank >= skill.MaxRank)
        {
            return (GameText.Get("hud.skills.max"), UiPalette.TextWarm);
        }

        ulong power = 0UL;
        _ = world.Progression?.Current?.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out power, out _, out _, out _, out _);
        if (LacksPower(world, skill, rank))
        {
            return (_notes[row].Get((power, GameText.Current.Version), static k => GameText.Format("hud.skills.req_power", new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)))), UiPalette.DangerText);
        }

        return rank == 0 ? (GameText.Get("hud.skills.need_master"), UiPalette.TextMuted) : (string.Empty, UiPalette.TextMuted);
    }

    private static int RemainingSeconds(IWorldCombatView world) =>
        (int)Math.Max(0L, (world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 999L) / 1000L);

    private ushort ResolveSelectedSkill(IWorldCombatView world)
    {
        if (_selectedSkillForBar != 0 && world.GetSkillRank(_selectedSkillForBar) > 0)
        {
            return _selectedSkillForBar;
        }

        for (int i = 0; i < _tabs.Shown.Count; i++)
        {
            if (world.GetSkillRank(_tabs.Shown[i].Id) > 0)
            {
                _selectedSkillForBar = _tabs.Shown[i].Id;
                return _selectedSkillForBar;
            }
        }

        return 0;
    }
}
