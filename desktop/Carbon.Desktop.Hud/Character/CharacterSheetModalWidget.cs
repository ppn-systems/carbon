// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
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
    private readonly AttributeUpgradePopupWidget _popup = new();
    private readonly CachedLabel<(string Hero, string RealmCode, int Version)> _identity = new();
    private readonly CachedLabel<(ulong Power, int Version)> _smText = new();
    private readonly CachedLabel<(ulong Potential, int Version)> _tnText = new();
    private readonly CachedText _pointsBadge = new();
    private readonly CachedLabel<(string Name, uint Points, bool Previewing)>[] _attributeRows = CachedLabel<(string Name, uint Points, bool Previewing)>.Rows(CharacterStatsPreview.Attributes.Length);
    private readonly CachedLabel<(string Cost, int Version)>[] _costLabels = CachedLabel<(string Cost, int Version)>.Rows(CharacterStatsPreview.Attributes.Length);

    public PrimaryAttributeId? UpgradePopupAttribute => _popup.ActiveAttribute;

    public void OpenUpgradePopup(PrimaryAttributeId attribute) => _popup.Open(attribute);

    public void CloseUpgradePopup() => _popup.Close();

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
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF rightCard = GetRightCardRect(in layout);
        return _popup.TryHitTestChoice(mousePos, world, in layout, in rightCard, out attribute, out amount);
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

        // Refresh preview once per frame here so the subsequent text pass sees matching numbers.
        _ = _preview.Update(world, world, cfg, hovered);
    }

    public void DrawTopOverlay(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        in Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF rightCard = GetRightCardRect(in layout);
        _popup.DrawOverlay(spriteBatch, geometryBatch, skin, fonts, in screenProj, in layout, in rightCard, world, mouseScreenPos);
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

        // Left card: Hero + Realm title (line 1), Exact SM (line 2), Exact TN (line 3), then derived stats
        RectangleF leftCard = GetLeftCardRect(in layout);
        float idPad = MathF.Round(10f * s);
        float idW = leftCard.Width - (idPad * 2f);
        string heroName = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        Carbon.Progression.Config.PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        byte realmTier = realm?.Tier ?? 1;
        string realmCode = realm?.Code ?? "forsaken_stray";
        string realmName = _identity.Get((heroName, realmCode, GameText.Current.Version), static k => GameText.PowerRealmName(k.RealmCode));
        float heroW = uiFont.MeasureString(heroName, scale: ts).Width;
        float sepW = uiFont.MeasureString(" · ", scale: ts).Width;
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, heroName, MathF.Min(heroW, idW * 0.45f), ts),
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(8f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);
        float realmX = leftCard.X + idPad + MathF.Min(heroW, idW * 0.45f);
        spriteBatch.DrawOutlinedString(
            uiFont,
            " · ",
            new Vector2(realmX, leftCard.Y + MathF.Round(8f * s)),
            UiPalette.TextMuted,
            black,
            1,
            ts);
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, realmName, MathF.Max(20f, leftCard.Right - idPad - realmX - sepW), ts),
            new Vector2(realmX + sepW, leftCard.Y + MathF.Round(8f * s)),
            PowerRealmPalette.Accent(realmTier),
            black,
            1,
            ts);

        string smLine = _smText.Get(
            (world.LocalPlayerPower, GameText.Current.Version),
            static k => GameText.Format(
                "character.power_exact",
                new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(k.Power))));
        spriteBatch.DrawOutlinedString(
            numericFont,
            NineSliceUiSkin.TruncateToWidth(numericFont, smLine, idW, ts),
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(30f * s)),
            UiPalette.TextPrimary,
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
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(50f * s)),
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

        string pointsText = _pointsBadge.Format("character.tn_badge", new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(tn)));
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
                (Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(cost1), GameText.Current.Version),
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
    }

    internal static RectangleF GetBackToInventoryButtonRectForTesting(in PlayerModalLayout layout) =>
        PlayerModalTabs.GetBackToInventoryButtonRect(in layout);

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
        float top = left.Y + MathF.Round(74f * s);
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
