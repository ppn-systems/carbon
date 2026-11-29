// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>
/// Race-gated Skills tab hosted inside <see cref="PlayerModalTabs"/>: 2-column grid showing all skills for the
/// character's race, rank evolution tiers, unlock level gates, and the 5-slot active bar assignment strip (ADR-048).
/// </summary>
internal sealed class ClassSkillsModalWidget
{
    private const int MaxRenderedCards = 10;
    private const int Columns = 2;

    private readonly List<SkillDefinition> _skills = new(12);
    private readonly ushort[] _equippedSlots = new ushort[HudLayout.SkillBarSlotCount];
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private readonly DerivedTextCache _skillSummaries = new("skill.", ".summary");
    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private readonly CachedText[] _rankLines = CreateCachedTextArray(MaxRenderedCards);
    private readonly CachedText[] _details = CreateCachedTextArray(MaxRenderedCards);

    private ushort _selectedSkillForBar;

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestUpgradeButton(IWorldCombatView world, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        _ = PlayerModalTabs.HasClassSkills(world, _skills);
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            if (GetUpgradeButtonRect(in layout, i).Contains(mousePos))
            {
                skillId = _skills[i].Id;
                _selectedSkillForBar = skillId;
                return true;
            }
        }

        skillId = 0;
        return false;
    }

    /// <summary>
    /// Handles clicks on skill cards (selecting a learned skill) or on the 5 bottom active bar slots (equipping/clearing) (ADR-048).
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
        _ = PlayerModalTabs.HasClassSkills(world, _skills);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);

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
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        _ = PlayerModalTabs.HasClassSkills(world, _skills);
        world.CopyEquippedSkillSlots(_equippedSlots);
        ushort selected = this.ResolveSelectedSkill(world);

        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);
        RectangleF contentCard = new(layout.ContentX, layout.ContentY, layout.ContentW, layout.ContentH);
        skin.DrawCard(spriteBatch, in contentCard, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);

        ushort unspent = world.LocalUnspentSkillPoints;
        float iconSize = MathF.Round(44f * s);
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            bool levelOk = world.LocalPlayerLevel >= skill.MinLevel;
            bool isSelected = rank > 0 && skill.Id == selected;
            RectangleF cardRect = GetCardRect(in layout, i);

            ColorRgba border = isSelected
                ? new ColorRgba(56, 189, 248, 255)
                : (rank > 0 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            skin.DrawInset(spriteBatch, in cardRect, CarbonUiPalette.SlotFill, border);

            RectangleF iconSocket = new(cardRect.X + MathF.Round(10f * s), cardRect.Y + MathF.Round(16f * s), iconSize, iconSize);
            skin.DrawSlot(spriteBatch, in iconSocket, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);

            RectangleF btnRect = GetUpgradeButtonRect(in layout, i);
            bool canAct = unspent > 0 && rank < skill.MaxRank && (levelOk || rank > 0);
            bool hover = mouseScreenPos.HasValue && btnRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in btnRect,
                canAct ? (hover ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill) : CarbonUiPalette.SlotFill,
                canAct ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle);
        }

        // Bottom 5-slot Active Bar strip
        RectangleF strip = GetBarStripRect(in layout);
        skin.DrawInset(spriteBatch, in strip, CarbonUiPalette.WindowFill, CarbonUiPalette.BorderOuter);
        for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
        {
            RectangleF slotRect = GetBarSlotRect(in layout, b);
            bool hasSkill = _equippedSlots[b] != 0;
            bool hover = mouseScreenPos.HasValue && slotRect.Contains(mouseScreenPos.Value);
            ColorRgba bdr = hover ? CarbonUiPalette.TextWarm : (hasSkill ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            skin.DrawSlot(spriteBatch, in slotRect, hasSkill ? CarbonUiPalette.CardFill : CarbonUiPalette.SlotFill, bdr);
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldCombatView world, int viewportWidth, int viewportHeight)
    {
        _ = PlayerModalTabs.HasClassSkills(world, _skills);
        world.CopyEquippedSkillSlots(_equippedSlots);
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;

        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF cardRect = GetCardRect(in layout, i);
            Vector2 center = new(cardRect.X + MathF.Round(32f * s), cardRect.Y + MathF.Round(38f * s));
            SkillBarWidget.DrawSkillGlyph(batch, skill.AnimArchetype, center, SkillBarWidget.ResolveAccentColor(skill), rank > 0, tier);
        }

        for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
        {
            ushort eqId = _equippedSlots[b];
            if (eqId == 0 || !TryFindSkill(_skills, eqId, out SkillDefinition? eqSkill))
            {
                continue;
            }

            byte rank = world.GetSkillRank(eqId);
            byte tier = SkillDefinition.ResolveTier(Math.Max((byte)1, rank));
            RectangleF slotRect = GetBarSlotRect(in layout, b);
            Vector2 center = new(slotRect.X + (slotRect.Width * 0.5f), slotRect.Y + (slotRect.Height * 0.5f));
            SkillBarWidget.DrawSkillGlyph(batch, eqSkill.AnimArchetype, center, SkillBarWidget.ResolveAccentColor(eqSkill), rank > 0, tier);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        _ = PlayerModalTabs.HasClassSkills(world, _skills);
        world.CopyEquippedSkillSlots(_equippedSlots);

        ushort sp = world.LocalUnspentSkillPoints;
        string raceLabel = world.Races.Current?.FindRace(world.LocalPlayerRaceId) is { } rDef
            ? GameText.Get(rDef.NameKey)
            : GameText.ClassName(world.LocalPlayerClass);
        PlayerModalTabs.DrawWindowChromeText(
            spriteBatch,
            font,
            in layout,
            _title.Format("hud.skills.title", new TextArg("class", raceLabel)),
            _points.Format("hud.skills.points", new TextArg("points", sp)),
            sp > 0);

        ColorRgba black = CarbonUiPalette.TextOutline;
        for (int i = 0; i < _skills.Count && i < MaxRenderedCards; i++)
        {
            SkillDefinition skill = _skills[i];
            byte rank = world.GetSkillRank(skill.Id);
            byte previewRank = rank > 0 ? rank : (byte)1;
            SkillSpec curSpec = skill.EvaluateRank(previewRank);
            RectangleF cardRect = GetCardRect(in layout, i);
            float textX = cardRect.X + MathF.Round(62f * s);
            float maxTextW = cardRect.Width - MathF.Round(152f * s);

            spriteBatch.DrawOutlinedString(
                font,
                CarbonUiSkin.TruncateToWidth(
                    font,
                    _rankLines[i].Format(
                        "hud.skills.rank_line",
                        new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                        new TextArg("rank", rank),
                        new TextArg("max", skill.MaxRank)),
                    maxTextW,
                    layout.TextScale),
                new Vector2(textX, cardRect.Y + MathF.Round(10f * s)),
                rank > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary,
                black,
                1,
                layout.TextScale);

            string detail = world.LocalPlayerLevel < skill.MinLevel && rank == 0
                ? _details[i].Format(
                    "hud.skills.locked_detail",
                    new TextArg("level", skill.MinLevel),
                    new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)))
                : _details[i].Format(
                    "hud.skills.detail",
                    new TextArg("summary", _skillSummaries.Text(skill.Code, skill.Summary)),
                    new TextArg("mp", (int)curSpec.ManaCost),
                    new TextArg("cd", curSpec.CooldownSeconds, decimals: 1));
            spriteBatch.DrawOutlinedString(
                font,
                CarbonUiSkin.TruncateToWidth(font, detail, maxTextW, 0.85f * layout.TextScale),
                new Vector2(textX, cardRect.Y + MathF.Round(36f * s)),
                CarbonUiPalette.TextMuted,
                black,
                1,
                0.85f * layout.TextScale);

            RectangleF btnRect = GetUpgradeButtonRect(in layout, i);
            bool levelOk = world.LocalPlayerLevel >= skill.MinLevel || rank > 0;
            string btnTxt = !levelOk
                ? GameText.Format("hud.skills.req_level", new TextArg("level", skill.MinLevel))
                : GameText.Get(rank >= skill.MaxRank ? "hud.skills.max" : (rank == 0 ? "hud.skills.unlock" : "hud.skills.rank_up"));
            bool activeBtn = sp > 0 && rank < skill.MaxRank && levelOk;
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, btnTxt, in btnRect, activeBtn ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 0.88f * layout.TextScale);
        }

        RectangleF strip = GetBarStripRect(in layout);
        string barCaption = GameText.Get("hud.skills.active_bar");
        spriteBatch.DrawOutlinedString(
            font,
            barCaption,
            new Vector2(strip.X + MathF.Round(14f * s), strip.Y + MathF.Round(24f * s)),
            CarbonUiPalette.TextMuted,
            black,
            1,
            layout.TextScale);

        for (int b = 0; b < HudLayout.SkillBarSlotCount; b++)
        {
            RectangleF slotRect = GetBarSlotRect(in layout, b);
            spriteBatch.DrawOutlinedString(
                font,
                (b + 1).ToString(CultureInfo.InvariantCulture),
                new Vector2(slotRect.X + 4f, slotRect.Y + 2f),
                _equippedSlots[b] != 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted,
                black,
                1,
                0.82f * layout.TextScale);
        }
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

    private static RectangleF GetCardRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        float pad = MathF.Round(12f * s);
        float gap = MathF.Round(10f * s);
        float cardW = (layout.ContentW - (pad * 2f) - gap) * 0.5f;
        float cardH = MathF.Round(78f * s);
        float rowGap = MathF.Round(8f * s);
        int col = index % Columns;
        int row = index / Columns;
        return new RectangleF(
            layout.ContentX + pad + (col * (cardW + gap)),
            layout.ContentY + pad + (row * (cardH + rowGap)),
            cardW,
            cardH);
    }

    private static RectangleF GetUpgradeButtonRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF card = GetCardRect(in layout, index);
        float btnW = MathF.Round(76f * s);
        float btnH = MathF.Round(34f * s);
        return new RectangleF(card.Right - btnW - MathF.Round(10f * s), card.Y + MathF.Round(22f * s), btnW, btnH);
    }

    private static RectangleF GetBarStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float pad = MathF.Round(12f * s);
        float stripH = MathF.Round(68f * s);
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
        float slotSize = MathF.Round(48f * s);
        float gap = MathF.Round(8f * s);
        float startX = strip.Right - MathF.Round(16f * s) - ((HudLayout.SkillBarSlotCount * slotSize) + ((HudLayout.SkillBarSlotCount - 1) * gap));
        return new RectangleF(startX + (slotIndex * (slotSize + gap)), strip.Y + MathF.Round(10f * s), slotSize, slotSize);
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
