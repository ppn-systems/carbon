// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Race-gated Skills tab hosted inside <see cref="PlayerModalTabs"/>: 2-column grid showing all skills for the
/// character's race, rank evolution tiers, scroll unlock state, and the 9-slot active bar assignment strip (ADR-048).
/// </summary>
internal sealed class ClassSkillsModalWidget
{
    private static readonly string[] s_slotNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    private readonly List<SkillDefinition> _allSkills = new(16);
    private readonly List<SkillDefinition> _skills = new(12);
    private readonly ushort[] _equippedSlots = new ushort[HudLayout.SkillBarSlotCount];
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly CachedText _points = new();
    private readonly CachedText[] _rankLines = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _details = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _actionButtons = CachedText.CreateArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly SkillTooltipBuilder _tooltip = new();

    private ushort _selectedSkillForBar;
    private bool _showPassives;

    // The mark of a skill not learned yet: a brass padlock in a dark box, built from whole-pixel blocks.
    private static void DrawPadlock(GeometryBatch batch, in RectangleF box)
    {
        batch.FillRectangle(in box, UiPalette.TextOutline);
        float unit = MathF.Max(1f, MathF.Round(box.Width / 9f));
        float x = MathF.Round(box.X + ((box.Width - (7f * unit)) * 0.5f));
        float y = MathF.Round(box.Y + ((box.Height - (8f * unit)) * 0.5f));
        ColorRgba brass = UiPalette.TextWarm;
        batch.FillRectangle(new RectangleF(x + (2f * unit), y, 3f * unit, unit), brass);
        batch.FillRectangle(new RectangleF(x + unit, y + unit, unit, 2f * unit), brass);
        batch.FillRectangle(new RectangleF(x + (5f * unit), y + unit, unit, 2f * unit), brass);
        batch.FillRectangle(new RectangleF(x, y + (3f * unit), 7f * unit, 5f * unit), brass);
        batch.FillRectangle(new RectangleF(x + (3f * unit), y + (4f * unit), unit, 2f * unit), UiPalette.TextOutline);
    }

    private void PopulateTabSkills(IWorldCombatView world)
    {
        _ = PlayerModalTabs.HasClassSkills(world, _allSkills);
        _skills.Clear();
        for (int i = 0; i < _allSkills.Count; i++)
        {
            if (_allSkills[i].IsPassive == _showPassives)
            {
                _skills.Add(_allSkills[i]);
            }
        }
    }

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

    internal static RectangleF GetBackToInventoryButtonRectForTesting(in PlayerModalLayout layout) =>
        PlayerModalTabs.GetBackToInventoryButtonRect(in layout);

    /// <summary>Switches between the Active and Passive skill tabs when one of the two tab headers is clicked.</summary>
    public bool TrySwitchTab(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        if (ClassSkillsLayout.GetTabRect(in layout, 0).Contains(mousePos))
        {
            _showPassives = false;
            return true;
        }

        if (ClassSkillsLayout.GetTabRect(in layout, 1).Contains(mousePos))
        {
            _showPassives = true;
            return true;
        }

        return false;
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
        if (_showPassives)
        {
            return false;
        }

        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);

        if (!isRightClick)
        {
            for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
            {
                if (ClassSkillsLayout.GetCardRect(in layout, i).Contains(mousePos) && !ClassSkillsLayout.GetUpgradeButtonRect(in layout, i).Contains(mousePos))
                {
                    if (world.GetSkillRank(_skills[i].Id) > 0)
                    {
                        _selectedSkillForBar = _skills[i].Id;
                        return false;
                    }
                }
            }
        }

        for (int s = 0; s < HudLayout.SkillBarSlotCount; s++)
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

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        ushort selected = _showPassives ? (ushort)0 : this.ResolveSelectedSkill(world);

        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, s);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, pointerDown), s);
        PlayerModalTabs.DrawBackToInventorySkin(spriteBatch, skin, in layout, mouseScreenPos, pointerDown);

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool activeTab = t == 1 == _showPassives;
            bool tabHover = mouseScreenPos.HasValue && tabRect.Contains(mouseScreenPos.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in tabRect, empty: false, tabHover, activeTab ? UiPalette.Ember : default);
        }

        float iconSize = MathF.Round(38f * s);
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool isSelected = rank > 0 && skill.Id == selected;
            bool isTraining = world.LocalTrainingSkillId == skill.Id;
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            bool hover = rank > 0 && !_showPassives && mouseScreenPos.HasValue && cardRect.Contains(mouseScreenPos.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in cardRect, empty: false, hover, isSelected ? UiPalette.Ember : isTraining ? UiPalette.GaugeFill : default);

            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            UiSurface.DrawSlot(spriteBatch, skin, in iconSocket, empty: rank == 0, hover: false);

            // A status badge, not a button: clicking it does nothing.
            RectangleF badge = ClassSkillsLayout.GetUpgradeButtonRect(in layout, i);
            UiSurface.DrawCard(spriteBatch, skin, in badge);
        }

        // Bottom 9-slot Active Bar strip (or passive mastery info banner)
        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in strip);
        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                bool hover = mouseScreenPos.HasValue && slotRect.Contains(mouseScreenPos.Value);
                UiSurface.DrawSlot(spriteBatch, skin, in slotRect, empty: _equippedSlots[b] == 0, hover);
            }
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldCombatView world, int viewportWidth, int viewportHeight)
    {
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, s);
        PlayerModalTabs.DrawBackToInventoryGeometry(batch, in layout);

        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            Vector2 center = new(cardRect.X + MathF.Round(27f * s), cardRect.Y + MathF.Round(31f * s));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier, s);
            float mark = MathF.Round(13f * s);
            RectangleF corner = new(cardRect.X + MathF.Round(34f * s), cardRect.Y + MathF.Round(37f * s), mark, mark);
            if (rank == 0)
            {
                DrawPadlock(batch, in corner);
            }
            else if (LacksPower(world, skill, rank))
            {
                UiGlyphs.DrawLacking(batch, corner);
            }
        }

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                ushort eqId = _equippedSlots[b];
                if (eqId == 0 || !SkillTooltipBuilder.TryFindSkill(_allSkills, eqId, out SkillDefinition? eqSkill))
                {
                    continue;
                }

                byte rank = world.GetSkillRank(eqId);
                byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
                RectangleF slotRect = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                Vector2 center = new(slotRect.X + (slotRect.Width * 0.5f), slotRect.Y + (slotRect.Height * 0.5f));
                SkillGlyphRenderer.Draw(batch, eqSkill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(eqSkill), rank > 0, tier);
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        _tooltip.Fonts = fonts; // the tooltip panel is drawn in the geometry pass after this one
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool isPassiveTab = t == 1;
            bool activeTab = isPassiveTab == _showPassives;
            string tabTxt = GameText.Get(t == 0 ? "hud.skills.tab_active" : "hud.skills.tab_passive");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, uiFont, tabTxt, in tabRect, activeTab ? UiPalette.TextPrimary : UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        string statusRight = GameText.Get("hud.skills.master_hint");
        bool trainingActive = world.LocalTrainingSkillId != 0;
        if (trainingActive && world.Skills.Current.TryGet(world.LocalTrainingSkillId, out SkillDefinition? trDef))
        {
            int remSec = (int)Math.Max(0L, (world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 999L) / 1000L);
            statusRight = _points.Format(
                "hud.skills.training_header",
                new TextArg("name", _skillNames.Text(trDef.Code, trDef.DisplayName)),
                new TextArg("rank", world.LocalTrainingTargetRank),
                new TextArg("time", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatDuration(remSec)));
        }

        RectangleF backBtn = PlayerModalTabs.GetBackToInventoryButtonRect(in layout);
        float titleW = MathF.Round(150f * s);
        UiWindowFrame.DrawTitle(spriteBatch, uiFont, GameText.Get("hud.skills.title"), layout.ContentX, layout.Oy, titleW, s);
        float statusLeft = layout.ContentX + titleW + MathF.Round(8f * s);
        float statusRightEdge = backBtn.X - MathF.Round(12f * s);
        float statusWidth = uiFont.MeasureString(statusRight, scale: UiMetrics.BodyScale).Width;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            statusRight,
            new Vector2(MathF.Max(statusLeft, statusRightEdge - statusWidth), layout.Oy + MathF.Round(13f * s)),
            statusRightEdge - statusLeft,
            trainingActive ? UiPalette.TextWarm : UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
        PlayerModalTabs.DrawBackToInventoryText(spriteBatch, uiFont, in layout);

        ColorRgba black = UiPalette.TextOutline;
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte previewRank = rank > 0 ? rank : (byte)1;
            SkillSpec curSpec = skill.EvaluateRank(previewRank);
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            RectangleF btnRect = ClassSkillsLayout.GetUpgradeButtonRect(in layout, i);
            float textX = cardRect.X + MathF.Round(52f * s);
            float maxTitleW = cardRect.Right - textX - MathF.Round(8f * s);
            float titleScale = UiMetrics.BodyScale;

            spriteBatch.DrawOutlinedString(
                uiFont,
                NineSliceUiSkin.TruncateToWidth(
                    uiFont,
                    _rankLines[i].Format(
                        "hud.skills.rank_line",
                        new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                        new TextArg("rank", rank),
                        new TextArg("max", skill.MaxRank)),
                    maxTitleW,
                    titleScale),
                new Vector2(textX, cardRect.Y + MathF.Round(6f * s)),
                rank > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                1,
                titleScale);

            int mpPct = (int)MathF.Round(curSpec.ManaCostPercent * 100f);
            Carbon.Progression.Config.ProgressionConfig? progCfg = world.Progression?.Current;
            ulong reqPower = 0UL;
            if (rank < skill.MaxRank && progCfg is not null)
            {
                _ = progCfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out reqPower, out _, out _, out _, out _);
            }

            bool isLockedPower = rank == 0 && reqPower > 0UL && world.LocalPlayerPower < reqPower;
            string detail;
            if (isLockedPower)
            {
                detail = _details[i].Format(
                    "hud.skills.locked_power_detail",
                    new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(reqPower)),
                    new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)));
            }
            else if (skill.IsPassive)
            {
                int bonusPct = SkillTooltipBuilder.MasteryBonusPercent(skill, rank);
                detail = _details[i].Format(
                    "hud.skills.detail_passive",
                    new TextArg("bonus", bonusPct),
                    new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)));
            }
            else if (curSpec.SelfHealRatio > 0f || curSpec.StaminaRestoreRatio > 0f)
            {
                int hpPct = (int)MathF.Round(curSpec.SelfHealRatio * 100f);
                int staPct = (int)MathF.Round(curSpec.StaminaRestoreRatio * 100f);
                detail = _details[i].Format(
                    "hud.skills.detail_restore_pct",
                    new TextArg("hp", hpPct),
                    new TextArg("sta", staPct),
                    new TextArg("mp", mpPct),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1));
            }
            else
            {
                int dmgPct = (int)MathF.Round(curSpec.DamageMultiplier * 100f);
                detail = _details[i].Format(
                    "hud.skills.detail_dmg_pct",
                    new TextArg("dmg", dmgPct),
                    new TextArg("mp", mpPct),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1));
            }

            float detailMaxW = MathF.Max(60f, btnRect.X - textX - MathF.Round(6f * s));
            float detailScale = UiMetrics.CaptionScale;
            BitmapFont detailFont = isLockedPower ? uiFont : numericFont;
            TextLayoutOptions wrap = new(detailMaxW, wordWrap: true);
            _ = SkillTooltipBuilder.DrawWrappedLine(
                spriteBatch,
                detailFont,
                detail,
                textX,
                cardRect.Y + MathF.Round(29f * s),
                detailMaxW,
                in wrap,
                detailScale,
                UiPalette.TextMuted,
                black,
                0f);

            ResolveCardActionButton(world, skill, rank, _actionButtons[i], out string btnTxt, out bool activeBtn);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, uiFont, btnTxt, in btnRect, btnRect.Width - MathF.Round(4f * s), activeBtn ? UiPalette.TextPrimary : UiPalette.TextMuted, black, UiMetrics.CaptionScale);
        }

        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        float maxCaptionW = _showPassives
            ? strip.Width - MathF.Round(20f * s)
            : MathF.Max(60f, ClassSkillsLayout.GetBarSlotRect(in layout, 0).X - strip.X - MathF.Round(22f * s));
        float capX = strip.X + MathF.Round(10f * s);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            GameText.Get(_showPassives ? "hud.skills.passive_bar" : "hud.skills.active_bar"),
            new Vector2(capX, strip.Y + MathF.Round(10f * s)),
            maxCaptionW,
            UiPalette.TextPrimary,
            black,
            UiMetrics.BodyScale);

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                spriteBatch.DrawOutlinedString(
                    numericFont,
                    s_slotNumbers[b],
                    new Vector2(slotRect.X + 4f, slotRect.Y + 2f),
                    _equippedSlots[b] != 0 ? UiPalette.TextWarm : UiPalette.TextMuted,
                    black,
                    1,
                    UiMetrics.CaptionScale);
            }
        }
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        _tooltip.DrawGeometry(batch, world, _allSkills, _skills, _equippedSlots, _showPassives, viewportWidth, viewportHeight, mouseScreenPos);
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        _tooltip.DrawText(spriteBatch, fonts, world, _allSkills, _skills, _equippedSlots, _showPassives, viewportWidth, viewportHeight, mouseScreenPos);
    }

    private ushort ResolveSelectedSkill(IWorldCombatView world)
    {
        if (_selectedSkillForBar != 0 && world.GetSkillRank(_selectedSkillForBar) > 0)
        {
            return _selectedSkillForBar;
        }

        for (int i = 0; i < _skills.Count; i++)
        {
            if (world.GetSkillRank(_skills[i].Id) > 0)
            {
                _selectedSkillForBar = _skills[i].Id;
                return _selectedSkillForBar;
            }
        }

        return 0;
    }

    private static void ResolveCardActionButton(IWorldCombatView world, SkillDefinition skill, byte rank, CachedText cache, out string text, out bool actionable)
    {
        if (world.LocalTrainingSkillId == skill.Id)
        {
            int remSec = (int)Math.Max(0L, (world.LocalTrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 999L) / 1000L);
            text = Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatDuration(remSec);
            actionable = true;
            return;
        }

        if (rank >= skill.MaxRank)
        {
            text = GameText.Get("hud.skills.max");
            actionable = false;
            return;
        }

        ulong reqPower = 0UL;
        if (world.Progression?.Current is { } progCfg)
        {
            _ = progCfg.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out reqPower, out _, out _, out _, out _);
        }

        if (rank == 0)
        {
            text = reqPower > 0UL && world.LocalPlayerPower < reqPower
                ? cache.Format("hud.skills.req_power", new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(reqPower)))
                : GameText.Get("hud.skills.need_master");
            actionable = false;
            return;
        }

        text = reqPower > 0UL && world.LocalPlayerPower < reqPower
            ? cache.Format("hud.skills.req_power", new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(reqPower)))
            : cache.Format("hud.skills.rank_short", new TextArg("rank", rank), new TextArg("max", skill.MaxRank));
        actionable = false;
    }
}
