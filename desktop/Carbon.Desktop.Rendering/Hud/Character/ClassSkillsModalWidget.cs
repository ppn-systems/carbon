// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Character;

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
    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private readonly CachedText[] _rankLines = CreateCachedTextArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly CachedText[] _details = CreateCachedTextArray(ClassSkillsLayout.MaxRenderedCards);
    private readonly SkillTooltipBuilder _tooltip = new();

    private ushort _selectedSkillForBar;
    private bool _showPassives;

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

    public bool TryHitTestBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout).Contains(mousePos);
    }

    internal static RectangleF GetBackToInventoryButtonRectForTesting(in PlayerModalLayout layout) =>
        PlayerModalTabs.GetBackToInventoryButtonRect(in layout);

    public bool TryHitTestUpgradeButton(IWorldCombatView world, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        if (ClassSkillsLayout.GetTabRect(in layout, 0).Contains(mousePos))
        {
            _showPassives = false;
            skillId = 0;
            return false;
        }

        if (ClassSkillsLayout.GetTabRect(in layout, 1).Contains(mousePos))
        {
            _showPassives = true;
            skillId = 0;
            return false;
        }

        this.PopulateTabSkills(world);
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            if (ClassSkillsLayout.GetUpgradeButtonRect(in layout, i).Contains(mousePos))
            {
                SkillDefinition skill = _skills[i];
                byte rank = world.GetSkillRank(skill.Id);
                if (rank == 0 && (!skill.IsPassive || world.LocalPlayerLevel < skill.MinLevel))
                {
                    break;
                }

                skillId = skill.Id;
                if (!skill.IsPassive)
                {
                    _selectedSkillForBar = skillId;
                }

                return true;
            }
        }

        skillId = 0;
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
        CarbonUiSkin skin,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        ushort selected = _showPassives ? (ushort)0 : this.ResolveSelectedSkill(world);

        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);
        PlayerModalTabs.DrawBackToInventorySkin(spriteBatch, skin, in layout, mouseScreenPos);
        RectangleF contentCard = new(layout.ContentX, layout.ContentY, layout.ContentW, layout.ContentH);
        skin.DrawCard(spriteBatch, in contentCard, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);

        for (int t = 0; t < 2; t++)
        {
            RectangleF tabRect = ClassSkillsLayout.GetTabRect(in layout, t);
            bool isPassiveTab = t == 1;
            bool activeTab = isPassiveTab == _showPassives;
            bool tabHover = mouseScreenPos.HasValue && tabRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in tabRect,
                activeTab ? CarbonUiPalette.ConfirmFill : (tabHover ? CarbonUiPalette.CardFill : CarbonUiPalette.SlotFill),
                activeTab ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
        }

        ushort unspent = world.LocalUnspentSkillPoints;
        float iconSize = MathF.Round(38f * s);
        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool isSelected = rank > 0 && skill.Id == selected;
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);

            ColorRgba border = isSelected
                ? new ColorRgba(56, 189, 248, 255)
                : (rank > 0 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            skin.DrawInset(spriteBatch, in cardRect, CarbonUiPalette.SlotFill, border);

            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            skin.DrawSlot(spriteBatch, in iconSocket, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);

            RectangleF btnRect = ClassSkillsLayout.GetUpgradeButtonRect(in layout, i);
            bool canUnlockPassive = rank == 0 && skill.IsPassive && world.LocalPlayerLevel >= skill.MinLevel;
            int upgradeCost = rank < skill.MaxRank && (rank > 0 || canUnlockPassive) ? world.GetSkillUpgradeCost(rank, skill.IsPassive) : 0;
            bool canAct = upgradeCost > 0 && unspent >= upgradeCost;
            bool hover = mouseScreenPos.HasValue && btnRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in btnRect,
                canAct ? (hover ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill) : CarbonUiPalette.SlotFill,
                canAct ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle);
        }

        // Bottom 9-slot Active Bar strip (or passive mastery info banner)
        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        skin.DrawInset(spriteBatch, in strip, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);
        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                bool hasSkill = _equippedSlots[b] != 0;
                bool hover = mouseScreenPos.HasValue && slotRect.Contains(mouseScreenPos.Value);
                ColorRgba bdr = hover ? CarbonUiPalette.TextWarm : (hasSkill ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
                skin.DrawSlot(spriteBatch, in slotRect, hasSkill ? CarbonUiPalette.CardFill : CarbonUiPalette.SlotFill, bdr);
            }
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldCombatView world, int viewportWidth, int viewportHeight)
    {
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;

        for (int i = 0; i < _skills.Count && i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF cardRect = ClassSkillsLayout.GetCardRect(in layout, i);
            Vector2 center = new(cardRect.X + MathF.Round(27f * s), cardRect.Y + MathF.Round(31f * s));
            SkillGlyphRenderer.Draw(batch, skill.AnimArchetype, center, SkillGlyphRenderer.ResolveAccentColor(skill), rank > 0, tier, scale: 0.88f);
        }

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                ushort eqId = _equippedSlots[b];
                if (eqId == 0 || !TryFindSkill(_allSkills, eqId, out SkillDefinition? eqSkill))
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
        BitmapFont uiFont = fonts.Ui;
        BitmapFont arcaneFont = fonts.Arcane;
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
            CarbonUiSkin.DrawCenteredText(spriteBatch, uiFont, tabTxt, in tabRect, activeTab ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, CarbonUiPalette.TextOutline, 0.80f * layout.TextScale);
        }

        ushort sp = world.LocalUnspentSkillPoints;
        string raceLabel = world.Races.Current?.FindRace(world.LocalPlayerRaceId) is { } rDef
            ? GameText.Get(rDef.NameKey)
            : GameText.ClassName(world.LocalPlayerClass);
        RectangleF backBtn = PlayerModalTabs.GetBackToInventoryButtonRect(in layout);
        PlayerModalTabs.DrawWindowChromeText(
            spriteBatch,
            uiFont,
            in layout,
            _title.Format("hud.skills.title", new TextArg("class", raceLabel)),
            _points.Format("hud.skills.points", new TextArg("points", sp)),
            sp > 0,
            rightReservedWidth: backBtn.Width + MathF.Round(12f * s));
        PlayerModalTabs.DrawBackToInventoryText(spriteBatch, uiFont, in layout);

        ColorRgba black = CarbonUiPalette.TextOutline;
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
            float titleScale = 0.86f * layout.TextScale;

            spriteBatch.DrawOutlinedString(
                arcaneFont,
                CarbonUiSkin.TruncateToWidth(
                    arcaneFont,
                    _rankLines[i].Format(
                        "hud.skills.rank_line",
                        new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                        new TextArg("rank", rank),
                        new TextArg("max", skill.MaxRank)),
                    maxTitleW,
                    titleScale),
                new Vector2(textX, cardRect.Y + MathF.Round(6f * s)),
                rank > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary,
                black,
                1,
                titleScale);

            int mpPct = (int)MathF.Round(curSpec.ManaCostPercent * 100f);
            bool isLockedLevel = world.LocalPlayerLevel < skill.MinLevel && rank == 0;
            string detail;
            if (isLockedLevel)
            {
                detail = _details[i].Format(
                    "hud.skills.locked_detail",
                    new TextArg("level", skill.MinLevel),
                    new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)));
            }
            else if (skill.IsPassive)
            {
                int bonusPct = (int)MathF.Round((curSpec.DamageMultiplier - 1f) * 100f);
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
            float detailScale = 0.71f * layout.TextScale;
            BitmapFont detailFont = isLockedLevel ? uiFont : numericFont;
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
                CarbonUiPalette.TextMuted,
                black,
                0f);

            ResolveCardActionButton(world, skill, rank, out string btnTxt, out bool activeBtn);
            CarbonUiSkin.DrawCenteredText(spriteBatch, uiFont, btnTxt, in btnRect, activeBtn ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 0.78f * layout.TextScale);
        }

        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);
        float maxCaptionW = _showPassives
            ? strip.Width - MathF.Round(20f * s)
            : MathF.Max(60f, ClassSkillsLayout.GetBarSlotRect(in layout, 0).X - strip.X - MathF.Round(22f * s));
        float capX = strip.X + MathF.Round(10f * s);
        string barCaption = CarbonUiSkin.TruncateToWidth(uiFont, GameText.Get(_showPassives ? "hud.skills.passive_bar" : "hud.skills.active_bar"), maxCaptionW, layout.TextScale);
        spriteBatch.DrawOutlinedString(
            uiFont,
            barCaption,
            new Vector2(capX, strip.Y + MathF.Round(10f * s)),
            CarbonUiPalette.TextPrimary,
            black,
            1,
            layout.TextScale);

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = ClassSkillsLayout.GetBarSlotRect(in layout, b);
                spriteBatch.DrawOutlinedString(
                    numericFont,
                    s_slotNumbers[b],
                    new Vector2(slotRect.X + 4f, slotRect.Y + 2f),
                    _equippedSlots[b] != 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted,
                    black,
                    1,
                    0.82f * layout.TextScale);
            }
        }
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        _tooltip.DrawGeometry(batch, font, world, _allSkills, _skills, _equippedSlots, _showPassives, viewportWidth, viewportHeight, mouseScreenPos);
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

    private static bool TryFindSkill(List<SkillDefinition> list, ushort skillId, out SkillDefinition found)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Id == skillId)
            {
                found = list[i];
                return true;
            }
        }

        found = null!;
        return false;
    }

    private static CachedText[] CreateCachedTextArray(int count)
    {
        CachedText[] arr = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new CachedText();
        }

        return arr;
    }

    private static void ResolveCardActionButton(IWorldCombatView world, SkillDefinition skill, byte rank, out string text, out bool actionable)
    {
        bool levelOk = world.LocalPlayerLevel >= skill.MinLevel || rank > 0;
        bool canAffordNext = world.CanUpgradeSkill(skill, rank, out int upgradeCost);
        if (rank == 0)
        {
            if (!levelOk)
            {
                text = GameText.Format("hud.skills.req_level", new TextArg("level", skill.MinLevel));
                actionable = false;
                return;
            }

            if (skill.IsPassive)
            {
                text = GameText.Format("hud.skills.unlock_cost", new TextArg("cost", upgradeCost));
                actionable = canAffordNext;
                return;
            }

            text = GameText.Get("hud.skills.need_scroll");
            actionable = false;
            return;
        }

        if (rank >= skill.MaxRank)
        {
            text = GameText.Get("hud.skills.max");
            actionable = false;
            return;
        }

        text = GameText.Format("hud.skills.upgrade_cost", new TextArg("cost", upgradeCost));
        actionable = canAffordNext;
    }
}
