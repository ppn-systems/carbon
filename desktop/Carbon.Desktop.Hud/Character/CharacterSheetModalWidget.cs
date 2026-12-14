// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Standalone Character Info modal (opened from Inventory <c>[I]</c> Details button) using the compact frame (ADR-021): header with
/// back-to-inventory button, left card with compact hero identity, XP bar, and cleanly grouped single-column derived
/// stats, and right card with attribute allocation and a single unspent-point readout.
/// </summary>
internal sealed class CharacterSheetModalWidget
{
    private static readonly ColorRgba s_previewText = new(120, 226, 150, 255);
    private static readonly ColorRgba s_stripeFill = new(255, 255, 255, 10);

    private readonly CharacterStatsPreview _preview = new();
    private readonly CachedLabel<(string Hero, string Power, HeroArchetypeClass Class, int Version)> _identity = new();
    private readonly CachedLabel<(ulong Potential, int Version)> _tnText = new();
    private readonly CachedText _pointsBadge = new();
    private readonly CachedLabel<(string Name, uint Points, bool Previewing)>[] _attributeRows = CachedLabel<(string Name, uint Points, bool Previewing)>.Rows(CharacterStatsPreview.Attributes.Length);
    private readonly CachedLabel<(string Cost, int Version)>[] _costLabels = CachedLabel<(string Cost, int Version)>.Rows(CharacterStatsPreview.Attributes.Length);
    private readonly CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>[] _popupLabels = CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>.Rows(3);

    public PrimaryAttributeId? UpgradePopupAttribute { get; private set; }

    public void OpenUpgradePopup(PrimaryAttributeId attribute) => this.UpgradePopupAttribute = attribute;

    public void CloseUpgradePopup() => this.UpgradePopupAttribute = null;

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestStatPlusButton(Vector2 mousePos, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            if (GetStatPlusRect(in layout, i).Contains(mousePos))
            {
                attribute = CharacterStatsPreview.Attributes[i];
                return true;
            }
        }

        attribute = PrimaryAttributeId.MaxHealth;
        return false;
    }

    public bool TryHitTestUpgradePopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out PrimaryAttributeId attribute,
        out ushort amount)
    {
        attribute = PrimaryAttributeId.MaxHealth;
        amount = 0;
        if (this.UpgradePopupAttribute is not PrimaryAttributeId attr)
        {
            return false;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF popupRect = GetUpgradePopupRect(in layout);
        if (!popupRect.Contains(mousePos))
        {
            this.UpgradePopupAttribute = null;
            return true;
        }

        Carbon.Progression.Config.ProgressionConfig? cfg = world.Progression?.Current;
        uint curSteps = world.GetAttributePoints(attr);
        ReadOnlySpan<ushort> choices = [1, 10, 100];
        for (int i = 0; i < choices.Length; i++)
        {
            if (GetUpgradePopupChoiceRect(in popupRect, i, layout.Scale).Contains(mousePos))
            {
                ushort steps = choices[i];
                ulong cost = cfg?.AttributeCost.ComputeBatchCost(curSteps, steps) ?? 0UL;
                if (cfg is not null && world.LocalPlayerPotential >= cost)
                {
                    attribute = attr;
                    amount = steps;
                    this.UpgradePopupAttribute = null;
                }

                return true;
            }
        }

        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);
        PlayerModalTabs.DrawBackToInventorySkin(spriteBatch, skin, in layout, mouseScreenPos);

        RectangleF leftCard = GetLeftCardRect(in layout);
        RectangleF rightCard = GetRightCardRect(in layout);
        skin.DrawCard(spriteBatch, in leftCard, UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, in rightCard, UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF statsBox = GetStatsRect(in layout);
        skin.DrawInset(spriteBatch, in statsBox, UiPalette.SlotFill, UiPalette.BorderSubtle);

        Carbon.Progression.Config.ProgressionConfig? cfg = world.Progression?.Current;
        PrimaryAttributeId? hovered = null;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            ulong cost1 = cfg?.AttributeCost.ComputeBatchCost(world.GetAttributePoints(attr), 1) ?? ulong.MaxValue;
            bool canAfford = cfg is not null && world.LocalPlayerPotential >= cost1;
            RectangleF rowBox = GetStatRowRect(in layout, i);
            RectangleF plusRect = GetStatPlusRect(in layout, i);
            bool hoverPlus = this.UpgradePopupAttribute is null && mouseScreenPos.HasValue && plusRect.Contains(mouseScreenPos.Value);
            if (hoverPlus)
            {
                hovered = attr;
            }

            skin.DrawInset(spriteBatch, in rowBox, hoverPlus && canAfford ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.BorderSubtle);
            skin.DrawButton(
                spriteBatch,
                in plusRect,
                canAfford ? (hoverPlus ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                canAfford ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        if (this.UpgradePopupAttribute is PrimaryAttributeId popupAttr && cfg is not null)
        {
            RectangleF popupRect = GetUpgradePopupRect(in layout);
            skin.DrawCard(spriteBatch, in popupRect, UiPalette.BorderActive, bodyAlpha: 250);
            uint curSteps = world.GetAttributePoints(popupAttr);
            ReadOnlySpan<ushort> choices = [1, 10, 100];
            for (int i = 0; i < choices.Length; i++)
            {
                RectangleF btn = GetUpgradePopupChoiceRect(in popupRect, i, layout.Scale);
                ulong cost = cfg.AttributeCost.ComputeBatchCost(curSteps, choices[i]);
                bool ok = world.LocalPlayerPotential >= cost;
                bool hov = ok && mouseScreenPos.HasValue && btn.Contains(mouseScreenPos.Value);
                skin.DrawButton(
                    spriteBatch,
                    in btn,
                    ok ? (hov ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                    ok ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
            }
        }

        // Refresh preview once per frame here so the subsequent text pass sees matching numbers.
        _ = _preview.Update(world, world, cfg, hovered);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        PlayerModalTabs.DrawBackToInventoryGeometry(batch, in layout);
        Carbon.Progression.Config.ProgressionConfig? cfg = world.Progression?.Current;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            ulong cost1 = cfg?.AttributeCost.ComputeBatchCost(world.GetAttributePoints(attr), 1) ?? ulong.MaxValue;
            ColorRgba plusColor = cfg is not null && world.LocalPlayerPotential >= cost1 ? UiPalette.TextPrimary : UiPalette.TextDisabled;
            UiGlyphs.DrawPlus(batch, GetStatPlusRect(in layout, i), plusColor);
        }

        // Alternating row stripes and subtle group dividers inside the derived-stats table
        RectangleF statsBox = GetStatsRect(in layout);
        float rowInsetX = MathF.Round(6f * s);
        for (int row = 0; row < CharacterStatsPreview.DisplayRowCount; row++)
        {
            RectangleF rowRect = GetDerivedStatRowRect(in layout, row);
            if ((row & 1) == 1)
            {
                batch.FillRectangle(rowRect, s_stripeFill);
            }

            if (row is 4 or 9)
            {
                float divY = rowRect.Bottom + MathF.Round(2f * s);
                batch.FillRectangle(
                    new RectangleF(statsBox.X + rowInsetX, divY, statsBox.Width - (rowInsetX * 2f), 1f),
                    UiPalette.BorderSubtle);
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
        BitmapFont numericFont = fonts.Numeric;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;

        PlayerModalTabs.DrawWindowChromeText(spriteBatch, uiFont, in layout, GameText.Get("character.title"));
        PlayerModalTabs.DrawBackToInventoryText(spriteBatch, uiFont, in layout);

        // Left card: compact identity + SM/TN readout + single-column derived stats
        RectangleF leftCard = GetLeftCardRect(in layout);
        float idPad = MathF.Round(10f * s);
        float idW = leftCard.Width - (idPad * 2f);
        string heroName = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        string smText = GameText.Format("hud.power_short", new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(world.LocalPlayerPower)));
        string identity = _identity.Get(
            (heroName, smText, world.LocalPlayerClass, GameText.Current.Version),
            static k => k.Class == HeroArchetypeClass.None
                ? $"{k.Hero} · {k.Power}"
                : $"{k.Hero} · {GameText.ClassName(k.Class)} · {k.Power}");
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, identity, idW, ts),
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(10f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);

        string tnText = _tnText.Get(
            (world.LocalPlayerPotential, GameText.Current.Version),
            static k => GameText.Format(
                "character.potential_exact",
                new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(k.Potential))));
        spriteBatch.DrawOutlinedString(
            numericFont,
            NineSliceUiSkin.TruncateToWidth(numericFont, tnText, idW, ts),
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(34f * s)),
            s_previewText,
            black,
            1,
            ts);

        this.DrawDerivedStatsText(spriteBatch, uiFont, numericFont, in layout);

        // Right card: Attributes + spendable TN readout
        RectangleF rightCard = GetRightCardRect(in layout);
        ulong tn = world.LocalPlayerPotential;
        float rPad = MathF.Round(12f * s);
        spriteBatch.DrawOutlinedString(
            uiFont,
            GameText.Get("character.attributes"),
            new Vector2(rightCard.X + rPad, rightCard.Y + MathF.Round(12f * s)),
            UiPalette.TextWarm,
            black,
            1,
            layout.TitleScale);

        string pointsText = _pointsBadge.Format("character.tn_badge", new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(tn)));
        float pointsW = numericFont.MeasureString(pointsText, scale: ts).Width;
        spriteBatch.DrawOutlinedString(
            numericFont,
            pointsText,
            new Vector2(rightCard.Right - rPad - pointsW, rightCard.Y + MathF.Round(15f * s)),
            tn >= 100UL ? s_previewText : UiPalette.TextMuted,
            black,
            1,
            ts);

        Carbon.Progression.Config.ProgressionConfig? cfg = world.Progression?.Current;
        float textPadX = MathF.Round(10f * s);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            RectangleF rowRect = GetStatRowRect(in layout, i);
            bool previewing = _preview.PreviewAttribute == attr;
            spriteBatch.DrawOutlinedString(
                numericFont,
                _attributeRows[i].Get(
                    (CharacterStatsPreview.NameOf(attr), world.GetAttributePoints(attr), previewing),
                    static k => $"{k.Name}  {k.Points}{(k.Previewing ? " > " + (k.Points + 1).ToString(CultureInfo.InvariantCulture) : string.Empty)}"),
                new Vector2(rowRect.X + textPadX, rowRect.Y + MathF.Round(7f * s)),
                previewing ? s_previewText : UiPalette.TextPrimary,
                black,
                1,
                ts);
        }

        BitmapFont captionFont = fonts.Caption;
        float captionScale = MathF.Max(1f, ts);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            RectangleF rowRect = GetStatRowRect(in layout, i);
            RectangleF plusRect = GetStatPlusRect(in layout, i);
            uint curSteps = world.GetAttributePoints(attr);
            ulong cost1 = cfg?.AttributeCost.ComputeBatchCost(curSteps, 1) ?? 0UL;
            string costStr = _costLabels[i].Get(
                (Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(cost1), GameText.Current.Version),
                static k => GameText.Format("character.tn_cost", new TextArg("tn", k.Cost)));
            float textW = plusRect.X - rowRect.X - MathF.Round(12f * s);
            string descLine = $"{_preview.DescribePerPoint(attr)} · {costStr}";
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                captionFont,
                descLine.AsSpan(),
                new Vector2(rowRect.X + textPadX, rowRect.Y + MathF.Round(29f * s)),
                textW,
                UiPalette.TextMuted,
                black,
                captionScale);
        }

        if (this.UpgradePopupAttribute is PrimaryAttributeId popupAttr && cfg is not null)
        {
            RectangleF popupRect = GetUpgradePopupRect(in layout);
            spriteBatch.DrawOutlinedString(
                uiFont,
                CharacterStatsPreview.NameOf(popupAttr),
                new Vector2(popupRect.X + MathF.Round(14f * s), popupRect.Y + MathF.Round(12f * s)),
                UiPalette.TextWarm,
                black,
                1,
                layout.TitleScale);

            uint curSteps = world.GetAttributePoints(popupAttr);
            ReadOnlySpan<ushort> choices = [1, 10, 100];
            for (int i = 0; i < choices.Length; i++)
            {
                ushort steps = choices[i];
                ulong cost = cfg.AttributeCost.ComputeBatchCost(curSteps, steps);
                bool ok = tn >= cost;
                RectangleF btn = GetUpgradePopupChoiceRect(in popupRect, i, s);
                string gainStr = FormatStepGain(popupAttr, cfg, steps);
                string choiceText = _popupLabels[i].Get(
                    (popupAttr, steps, cost, ok, GameText.Current.Version),
                    _ => GameText.Format("character.tn_cost_choice", new TextArg("gain", gainStr), new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(cost))));
                NineSliceUiSkin.DrawCenteredText(
                    spriteBatch,
                    uiFont,
                    choiceText,
                    in btn,
                    ok ? UiPalette.TextPrimary : UiPalette.TextDisabled,
                    black,
                    ts);
            }
        }
    }

    internal static RectangleF GetBackToInventoryButtonRectForTesting(in PlayerModalLayout layout) =>
        PlayerModalTabs.GetBackToInventoryButtonRect(in layout);

    private static string FormatStepGain(PrimaryAttributeId attr, Carbon.Progression.Config.ProgressionConfig cfg, ushort steps)
    {
        Carbon.Progression.Characters.StatBlock? eff = cfg.Attributes.Get(attr);
        if (eff is null)
        {
            return $"+{steps}";
        }

        return attr switch
        {
            PrimaryAttributeId.MaxHealth => $"+{Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact((ulong)MathF.Round(eff.MaxHealth * steps))} {GameText.Get("stat.unit_hp")}",
            PrimaryAttributeId.MaxMana => $"+{Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact((ulong)MathF.Round(eff.MaxMana * steps))} {GameText.Get("stat.unit_mp")}",
            PrimaryAttributeId.Attack => $"+{MathF.Round(eff.Attack * 100f * steps):0.#}%",
            PrimaryAttributeId.SpellPower => $"+{MathF.Round(eff.SpellPower * 100f * steps):0.#}%",
            PrimaryAttributeId.Defense => $"+{MathF.Round(eff.Defense * steps):0.#}",
            PrimaryAttributeId.MagicResist => $"+{MathF.Round(eff.MagicResist * steps):0.#}",
            _ => $"+{steps}",
        };
    }

    private static RectangleF GetLeftCardRect(in PlayerModalLayout layout)
    {
        float leftW = MathF.Round(248f * layout.Scale);
        return new RectangleF(layout.ContentX, layout.ContentY, leftW, layout.ContentH);
    }

    private static RectangleF GetRightCardRect(in PlayerModalLayout layout)
    {
        float leftW = MathF.Round(248f * layout.Scale);
        float gap = MathF.Round(12f * layout.Scale);
        return new RectangleF(layout.ContentX + leftW + gap, layout.ContentY, layout.ContentW - leftW - gap, layout.ContentH);
    }

    private static RectangleF GetStatsRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF left = GetLeftCardRect(in layout);
        float pad = MathF.Round(8f * s);
        float top = left.Y + MathF.Round(56f * s);
        return new RectangleF(left.X + pad, top, left.Width - (pad * 2f), left.Bottom - top - MathF.Round(8f * s));
    }

    private static RectangleF GetDerivedStatRowRect(in PlayerModalLayout layout, int displayRow)
    {
        float s = layout.Scale;
        RectangleF statsBox = GetStatsRect(in layout);
        float padX = MathF.Round(4f * s);
        float padY = MathF.Round(6f * s);
        float groupGap = MathF.Round(5f * s);
        float availH = statsBox.Height - (padY * 2f) - (groupGap * 2f);
        float rowH = MathF.Floor(availH / CharacterStatsPreview.DisplayRowCount);
        int extraGroups = displayRow >= 10 ? 2 : (displayRow >= 5 ? 1 : 0);
        float y = statsBox.Y + padY + (displayRow * rowH) + (extraGroups * groupGap);
        return new RectangleF(statsBox.X + padX, y, statsBox.Width - (padX * 2f), rowH);
    }

    private static RectangleF GetStatRowRect(in PlayerModalLayout layout, int rowIndex)
    {
        float s = layout.Scale;
        RectangleF rightCard = GetRightCardRect(in layout);
        float pad = MathF.Round(12f * s);
        return new RectangleF(
            rightCard.X + pad,
            rightCard.Y + MathF.Round(44f * s) + (rowIndex * MathF.Round(63f * s)),
            rightCard.Width - (pad * 2f),
            MathF.Round(57f * s));
    }

    private static RectangleF GetStatPlusRect(in PlayerModalLayout layout, int rowIndex)
    {
        float s = layout.Scale;
        RectangleF row = GetStatRowRect(in layout, rowIndex);
        float btn = MathF.Round(34f * s);
        return new RectangleF(row.Right - btn - MathF.Round(10f * s), row.Y + MathF.Floor((row.Height - btn) * 0.5f), btn, btn);
    }

    private static RectangleF GetUpgradePopupRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightCard = GetRightCardRect(in layout);
        float w = MathF.Round(240f * s);
        float h = MathF.Round(176f * s);
        return new RectangleF(
            rightCard.X + MathF.Floor((rightCard.Width - w) * 0.5f),
            rightCard.Y + MathF.Floor((rightCard.Height - h) * 0.5f),
            w,
            h);
    }

    private static RectangleF GetUpgradePopupChoiceRect(in RectangleF popupRect, int index, float s)
    {
        float pad = MathF.Round(14f * s);
        float btnH = MathF.Round(36f * s);
        float gap = MathF.Round(6f * s);
        return new RectangleF(
            popupRect.X + pad,
            popupRect.Y + MathF.Round(44f * s) + (index * (btnH + gap)),
            popupRect.Width - (pad * 2f),
            btnH);
    }

    // Maps display row [0..13] into CharacterStatsPreview stat index: Survival, Offense, Defense & Mobility.
    private static int GetGroupedStatIndex(int displayRow) => displayRow switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        3 => 12,
        4 => 13,
        5 => 3,
        6 => 4,
        7 => 7,
        8 => 8,
        9 => 9,
        10 => 5,
        11 => 6,
        12 => 11,
        _ => 10,
    };

    private void DrawDerivedStatsText(SpriteBatch spriteBatch, BitmapFont uiFont, BitmapFont numericFont, in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF statsBox = GetStatsRect(in layout);

        if (_preview.Config is null)
        {
            spriteBatch.DrawOutlinedString(
                uiFont,
                GameText.Get("character.syncing"),
                new Vector2(statsBox.X + MathF.Round(10f * s), statsBox.Y + MathF.Round(12f * s)),
                UiPalette.TextMuted,
                black,
                1,
                ts);
            return;
        }

        float padX = MathF.Round(6f * s);
        float padY = MathF.Round(3f * s);
        Span<float> valueWidths = stackalloc float[CharacterStatsPreview.DisplayRowCount];
        for (int row = 0; row < CharacterStatsPreview.DisplayRowCount; row++)
        {
            int statIdx = GetGroupedStatIndex(row);
            RectangleF rowRect = GetDerivedStatRowRect(in layout, row);
            string value = _preview.GetDisplayStat(statIdx, out _);
            float valueW = numericFont.MeasureString(value, scale: ts).Width;
            valueWidths[row] = valueW;
            float valueRight = rowRect.Right - padX;
            float labelX = rowRect.X + padX;
            float labelW = MathF.Max(0f, valueRight - valueW - labelX - MathF.Round(6f * s));
            float textY = rowRect.Y + padY;

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                uiFont,
                CharacterStatsPreview.StatLabel(statIdx),
                new Vector2(labelX, textY),
                labelW,
                UiPalette.TextMuted,
                black,
                ts);
        }

        for (int row = 0; row < CharacterStatsPreview.DisplayRowCount; row++)
        {
            int statIdx = GetGroupedStatIndex(row);
            RectangleF rowRect = GetDerivedStatRowRect(in layout, row);
            string value = _preview.GetDisplayStat(statIdx, out bool changes);
            float valueRight = rowRect.Right - padX;
            spriteBatch.DrawOutlinedString(
                numericFont,
                value,
                new Vector2(valueRight - valueWidths[row], rowRect.Y + padY),
                changes ? s_previewText : UiPalette.TextPrimary,
                black,
                1,
                ts);
        }
    }
}
