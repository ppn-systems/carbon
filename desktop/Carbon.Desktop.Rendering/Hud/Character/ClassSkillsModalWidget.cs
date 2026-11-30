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
    private const int MaxRenderedCards = 10;
    private const int Columns = 2;

    private static readonly string[] s_slotNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    private readonly List<SkillDefinition> _allSkills = new(16);
    private readonly List<SkillDefinition> _skills = new(12);
    private readonly ushort[] _equippedSlots = new ushort[HudLayout.SkillBarSlotCount];
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly DerivedTextCache _scrollNames = new("item.", ".name");
    private readonly DerivedTextCache _statusNames = new("status_effects.", ".name");
    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private readonly CachedText[] _rankLines = CreateCachedTextArray(MaxRenderedCards);
    private readonly CachedText[] _details = CreateCachedTextArray(MaxRenderedCards);
    private readonly CachedText _tipHeader = new();
    private readonly CachedText _tipPower = new();
    private readonly CachedText _tipCost = new();
    private readonly CachedText _tipProc = new();
    private readonly CachedText _tipProgress = new();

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
        if (GetTabRect(in layout, 0).Contains(mousePos))
        {
            _showPassives = false;
            skillId = 0;
            return false;
        }

        if (GetTabRect(in layout, 1).Contains(mousePos))
        {
            _showPassives = true;
            skillId = 0;
            return false;
        }

        this.PopulateTabSkills(world);
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            if (GetUpgradeButtonRect(in layout, i).Contains(mousePos))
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
            for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
            {
                if (GetCardRect(in layout, i).Contains(mousePos) && !GetUpgradeButtonRect(in layout, i).Contains(mousePos))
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
            RectangleF barRect = GetBarSlotRect(in layout, s);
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
            RectangleF tabRect = GetTabRect(in layout, t);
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
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool isSelected = rank > 0 && skill.Id == selected;
            RectangleF cardRect = GetCardRect(in layout, i);

            ColorRgba border = isSelected
                ? new ColorRgba(56, 189, 248, 255)
                : (rank > 0 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            skin.DrawInset(spriteBatch, in cardRect, CarbonUiPalette.SlotFill, border);

            RectangleF iconSocket = new(cardRect.X + MathF.Round(8f * s), cardRect.Y + MathF.Round(12f * s), iconSize, iconSize);
            skin.DrawSlot(spriteBatch, in iconSocket, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);

            RectangleF btnRect = GetUpgradeButtonRect(in layout, i);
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
        RectangleF strip = GetBarStripRect(in layout);
        skin.DrawInset(spriteBatch, in strip, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);
        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = GetBarSlotRect(in layout, b);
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

        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF cardRect = GetCardRect(in layout, i);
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
                RectangleF slotRect = GetBarSlotRect(in layout, b);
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
            RectangleF tabRect = GetTabRect(in layout, t);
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
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte previewRank = rank > 0 ? rank : (byte)1;
            SkillSpec curSpec = skill.EvaluateRank(previewRank);
            RectangleF cardRect = GetCardRect(in layout, i);
            RectangleF btnRect = GetUpgradeButtonRect(in layout, i);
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
            _ = DrawWrappedLine(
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

            bool levelOk = world.LocalPlayerLevel >= skill.MinLevel || rank > 0;
            int upgradeCost = rank < skill.MaxRank && (rank > 0 || (skill.IsPassive && levelOk)) ? world.GetSkillUpgradeCost(rank, skill.IsPassive) : 0;
            string btnTxt;
            bool activeBtn;
            if (rank == 0)
            {
                if (!levelOk)
                {
                    btnTxt = GameText.Format("hud.skills.req_level", new TextArg("level", skill.MinLevel));
                    activeBtn = false;
                }
                else if (skill.IsPassive)
                {
                    btnTxt = GameText.Format("hud.skills.unlock_cost", new TextArg("cost", upgradeCost));
                    activeBtn = upgradeCost > 0 && sp >= upgradeCost;
                }
                else
                {
                    btnTxt = GameText.Get("hud.skills.need_scroll");
                    activeBtn = false;
                }
            }
            else if (rank >= skill.MaxRank)
            {
                btnTxt = GameText.Get("hud.skills.max");
                activeBtn = false;
            }
            else
            {
                btnTxt = GameText.Format("hud.skills.upgrade_cost", new TextArg("cost", upgradeCost));
                activeBtn = upgradeCost > 0 && sp >= upgradeCost;
            }

            CarbonUiSkin.DrawCenteredText(spriteBatch, uiFont, btnTxt, in btnRect, activeBtn ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 0.78f * layout.TextScale);
        }

        RectangleF strip = GetBarStripRect(in layout);
        float maxCaptionW = _showPassives
            ? strip.Width - MathF.Round(20f * s)
            : MathF.Max(60f, GetBarSlotRect(in layout, 0).X - strip.X - MathF.Round(22f * s));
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
        float hintScale = 0.80f * layout.TextScale;
        string barHint = CarbonUiSkin.TruncateToWidth(uiFont, GameText.Get(_showPassives ? "hud.skills.passive_bar_hint" : "hud.skills.active_bar_hint"), maxCaptionW, hintScale);
        spriteBatch.DrawOutlinedString(
            uiFont,
            barHint,
            new Vector2(capX, strip.Y + MathF.Round(30f * s)),
            CarbonUiPalette.TextMuted,
            black,
            1,
            hintScale);

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                RectangleF slotRect = GetBarSlotRect(in layout, b);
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
        if (!this.TryBuildHoverTooltip(world, font, viewportWidth, viewportHeight, mouseScreenPos, out SkillDefinition skill, out _, out RectangleF tipRect, out _))
        {
            return;
        }

        ColorRgba accent = SkillGlyphRenderer.ResolveAccentColor(skill);
        float s = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight).Scale;
        batch.FillRectangle(tipRect, CarbonUiPalette.WindowFill);
        batch.FillRectangle(new RectangleF(tipRect.X, tipRect.Y, tipRect.Width, MathF.Max(2f, MathF.Round(3f * s))), accent);
        batch.DrawRectangle(tipRect, accent, 1.5f);
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        if (!this.TryBuildHoverTooltip(
                world,
                fonts.Ui,
                viewportWidth,
                viewportHeight,
                mouseScreenPos,
                out SkillDefinition skill,
                out byte rank,
                out RectangleF tipRect,
                out TooltipTextBlock text))
        {
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        float tipScale = 0.82f * layout.TextScale;
        float padX = MathF.Round(10f * s);
        float padY = MathF.Round(8f * s);
        float innerW = tipRect.Width - (padX * 2f);
        float gap = MathF.Round(3f * s);
        ColorRgba black = CarbonUiPalette.TextOutline;
        TextLayoutOptions wrap = new(innerW, wordWrap: true);

        float x = tipRect.X + padX;
        float y = tipRect.Y + padY;

        y = DrawWrappedLine(spriteBatch, fonts.Arcane, text.Header, x, y, innerW, in wrap, tipScale, rank > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary, black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Ui, text.Summary, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextPrimary, black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Numeric, text.Power, x, y, innerW, in wrap, tipScale, SkillGlyphRenderer.ResolveAccentColor(skill), black, gap);
        y = DrawWrappedLine(spriteBatch, fonts.Numeric, text.Cost, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextMuted, black, gap);
        if (text.Proc is { Length: > 0 } proc)
        {
            y = DrawWrappedLine(spriteBatch, fonts.Ui, proc, x, y, innerW, in wrap, tipScale, CarbonUiPalette.TextMuted, black, gap);
        }

        _ = DrawWrappedLine(spriteBatch, fonts.Ui, text.Progress, x, y, innerW, in wrap, tipScale, rank > 0 ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.TextWarm, black, 0f);
    }

    private readonly record struct TooltipTextBlock(
        string Header,
        string Summary,
        string Power,
        string Cost,
        string? Proc,
        string Progress);

    private bool TryBuildHoverTooltip(
        IWorldReadModel world,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        out SkillDefinition skill,
        out byte rank,
        out RectangleF tipRect,
        out TooltipTextBlock text)
    {
        if (!mouseScreenPos.HasValue)
        {
            skill = null!;
            rank = 0;
            tipRect = default;
            text = default;
            return false;
        }

        this.PopulateTabSkills(world);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        if (!this.TryFindHoveredSkill(in layout, mouseScreenPos.Value, out skill))
        {
            rank = 0;
            tipRect = default;
            text = default;
            return false;
        }

        rank = world.GetSkillRank(skill.Id);
        byte previewRank = rank > 0 ? rank : (byte)1;
        SkillSpec curSpec = skill.EvaluateRank(previewRank);

        string header = _tipHeader.Format(
            "hud.skills.tip_header",
            new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
            new TextArg("rank", rank),
            new TextArg("max", skill.MaxRank));

        string summary = _skillSummaries.Text(skill.Code, skill.Summary);

        string power;
        if (skill.IsPassive)
        {
            int bonusPct = (int)MathF.Round((curSpec.DamageMultiplier - 1f) * 100f);
            power = _tipPower.Format("hud.skills.tip_damage", new TextArg("dmg", 100 + bonusPct));
        }
        else if (curSpec.SelfHealRatio > 0f || curSpec.StaminaRestoreRatio > 0f)
        {
            power = _tipPower.Format(
                "hud.skills.tip_restore",
                new TextArg("hp", (int)MathF.Round(curSpec.SelfHealRatio * 100f)),
                new TextArg("sta", (int)MathF.Round(curSpec.StaminaRestoreRatio * 100f)));
        }
        else if (curSpec.Radius > 0f)
        {
            power = _tipPower.Format(
                "hud.skills.tip_damage_aoe",
                new TextArg("dmg", (int)MathF.Round(curSpec.DamageMultiplier * 100f)),
                new TextArg("radius", (int)MathF.Round(curSpec.Radius)));
        }
        else
        {
            power = _tipPower.Format(
                "hud.skills.tip_damage",
                new TextArg("dmg", (int)MathF.Round(curSpec.DamageMultiplier * 100f)));
        }

        string cost;
        if (skill.IsPassive)
        {
            cost = GameText.Get("hud.skills.tip_passive_always");
        }
        else
        {
            int mpPct = (int)MathF.Round(curSpec.ManaCostPercent * 100f);
            int staPct = (int)MathF.Round(curSpec.StaminaCostPercent * 100f);
            int mpFlat = (int)MathF.Ceiling(curSpec.ComputeManaCost(world.LocalPlayerMaxMana));
            int staFlat = (int)MathF.Ceiling(curSpec.ComputeStaminaCost(world.LocalPlayerMaxStamina));
            cost = staPct > 0
                ? _tipCost.Format(
                    "hud.skills.tip_cost_both",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("sta_pct", staPct),
                    new TextArg("sta", staFlat),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1))
                : _tipCost.Format(
                    "hud.skills.tip_cost_mp",
                    new TextArg("mp_pct", mpPct),
                    new TextArg("mp", mpFlat),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1));
        }

        string? proc = skill.ProcEffectKey is { Length: > 0 } procKey
            ? _tipProc.Format(
                "hud.skills.tip_proc",
                new TextArg("effect", _statusNames.Text(procKey, procKey)),
                new TextArg("chance", (int)MathF.Round(skill.ProcChance * 100f)),
                new TextArg("level", curSpec.ProcLevel))
            : null;

        string progress;
        if (rank == 0)
        {
            if (skill.IsPassive)
            {
                int unlockCost = world.GetSkillUpgradeCost(0, isPassive: true);
                progress = _tipProgress.Format("hud.skills.tip_unlock_passive", new TextArg("level", skill.MinLevel), new TextArg("cost", unlockCost));
            }
            else
            {
                string scrollName = _scrollNames.Text(skill.UnlockScrollCode, skill.UnlockScrollCode);
                progress = world.LocalPlayerLevel < skill.MinLevel
                    ? _tipProgress.Format("hud.skills.tip_unlock_lvl", new TextArg("level", skill.MinLevel), new TextArg("scroll", scrollName))
                    : _tipProgress.Format("hud.skills.tip_unlock_scroll", new TextArg("scroll", scrollName));
            }
        }
        else if (rank < skill.MaxRank)
        {
            SkillSpec nextSpec = skill.EvaluateRank((byte)(rank + 1));
            int costSp = world.GetSkillUpgradeCost(rank, skill.IsPassive);
            bool isRestore = nextSpec.SelfHealRatio > 0f || nextSpec.StaminaRestoreRatio > 0f;
            int nextVal = skill.IsPassive
                ? (int)MathF.Round((nextSpec.DamageMultiplier - 1f) * 100f)
                : (isRestore
                    ? (int)MathF.Round(MathF.Max(nextSpec.SelfHealRatio, nextSpec.StaminaRestoreRatio) * 100f)
                    : (int)MathF.Round(nextSpec.DamageMultiplier * 100f));
            progress = _tipProgress.Format(
                skill.IsPassive ? "hud.skills.tip_next_rank_passive" : (isRestore ? "hud.skills.tip_next_rank_restore" : "hud.skills.tip_next_rank"),
                new TextArg("next", rank + 1),
                new TextArg("max", skill.MaxRank),
                new TextArg("val", nextVal),
                new TextArg("cost", costSp));
        }
        else
        {
            progress = GameText.Get("hud.skills.tip_max_rank");
        }

        text = new TooltipTextBlock(header, summary, power, cost, proc, progress);

        float s = layout.Scale;
        float tipScale = 0.82f * layout.TextScale;
        float tipW = MathF.Round(286f * s * layout.TextScale);
        float padX = MathF.Round(10f * s);
        float padY = MathF.Round(8f * s);
        float gap = MathF.Round(3f * s);
        float innerW = tipW - (padX * 2f);

        float totalH = (padY * 2f)
            + font.MeasureString(header, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(summary, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(power, innerW, wordWrap: true, tipScale).Height + gap
            + font.MeasureString(cost, innerW, wordWrap: true, tipScale).Height + gap
            + (proc is not null ? font.MeasureString(proc, innerW, wordWrap: true, tipScale).Height + gap : 0f)
            + font.MeasureString(progress, innerW, wordWrap: true, tipScale).Height;

        float tx = Math.Clamp(mouseScreenPos.Value.X + MathF.Round(16f * s), 12f, MathF.Max(12f, viewportWidth - tipW - 12f));
        float ty = Math.Clamp(mouseScreenPos.Value.Y - totalH - MathF.Round(10f * s), 12f, MathF.Max(12f, viewportHeight - totalH - 12f));
        tipRect = new RectangleF(tx, ty, tipW, MathF.Ceiling(totalH));
        return true;
    }

    private bool TryFindHoveredSkill(in PlayerModalLayout layout, Vector2 mousePos, out SkillDefinition found)
    {
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            if (GetCardRect(in layout, i).Contains(mousePos))
            {
                found = _skills[i];
                return true;
            }
        }

        if (!_showPassives)
        {
            for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
            {
                ushort eqId = _equippedSlots[b];
                if (eqId != 0 && GetBarSlotRect(in layout, b).Contains(mousePos) && TryFindSkill(_allSkills, eqId, out found))
                {
                    return true;
                }
            }
        }

        found = null!;
        return false;
    }

    private static float DrawWrappedLine(
        SpriteBatch spriteBatch,
        BitmapFont font,
        string text,
        float x,
        float y,
        float maxWidth,
        in TextLayoutOptions wrap,
        float scale,
        ColorRgba color,
        ColorRgba outline,
        float gap)
    {
        spriteBatch.DrawOutlinedString(font, text, new Vector2(x, y), in wrap, color, outline, 1, scale);
        return y + font.MeasureString(text, maxWidth, wordWrap: true, scale).Height + gap;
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

    private static RectangleF GetTabRect(in PlayerModalLayout layout, int tabIndex)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float gap = MathF.Round(8f * s);
        float tabW = MathF.Round(132f * s);
        float tabH = MathF.Round(22f * s);
        return new RectangleF(
            layout.ContentX + pad + (tabIndex * (tabW + gap)),
            layout.ContentY + MathF.Round(6f * s),
            tabW,
            tabH);
    }

    private static RectangleF GetCardRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float gap = MathF.Round(8f * s);
        float cardW = (layout.ContentW - (pad * 2f) - gap) * 0.5f;
        float cardH = MathF.Round(61f * s);
        float rowGap = MathF.Round(5f * s);
        float topOffset = MathF.Round(34f * s);
        int col = index % Columns;
        int row = index / Columns;
        return new RectangleF(
            layout.ContentX + pad + (col * (cardW + gap)),
            layout.ContentY + topOffset + (row * (cardH + rowGap)),
            cardW,
            cardH);
    }

    private static RectangleF GetUpgradeButtonRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF card = GetCardRect(in layout, index);
        float btnW = MathF.Round(66f * s);
        float btnH = MathF.Round(26f * s);
        return new RectangleF(card.Right - btnW - MathF.Round(8f * s), card.Y + MathF.Round(30f * s), btnW, btnH);
    }

    private static RectangleF GetBarStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float stripH = MathF.Round(56f * s);
        return new RectangleF(
            layout.ContentX + pad,
            layout.ContentY + layout.ContentH - stripH - pad,
            layout.ContentW - (pad * 2f),
            stripH);
    }

    private static RectangleF GetBarSlotRect(in PlayerModalLayout layout, int slotIndex)
    {
        float s = layout.Scale;
        RectangleF strip = GetBarStripRect(in layout);
        float slotSize = MathF.Round(30f * s);
        float gap = MathF.Round(4f * s);
        float startX = strip.Right - MathF.Round(10f * s) - ((HudLayout.SkillBarSlotCount * slotSize) + ((HudLayout.SkillBarSlotCount - 1) * gap));
        return new RectangleF(startX + (slotIndex * (slotSize + gap)), strip.Y + MathF.Round(13f * s), slotSize, slotSize);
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
}
