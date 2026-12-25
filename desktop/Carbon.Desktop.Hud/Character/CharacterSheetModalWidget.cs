// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Standalone Character Info modal (opened from Inventory <c>[I]</c> Details button) using the compact frame (ADR-021): header with
/// back-to-inventory button, left card with compact hero identity, exact SM/TN readout, and cleanly grouped single-column derived
/// stats, and right card with scrollable attribute allocation (core uncapped + special capped).
/// </summary>
internal sealed class CharacterSheetModalWidget
{
    internal const int VisibleAttributeRows = 6;
    private static readonly int s_maxScrollOffset = Math.Max(0, CharacterStatsPreview.Attributes.Length - VisibleAttributeRows);
    private static readonly ColorRgba s_previewText = new(120, 226, 150, 255);
    private static readonly ColorRgba s_stripeFill = new(255, 255, 255, 10);

    private readonly CharacterStatsPreview _preview = new();
    private readonly AttributeUpgradePopupWidget _popup = new();
    private readonly RespecConfirmPopupWidget _respecPopup = new();
    private readonly CachedLabel<(bool Creative, int Count, int Version)> _respecBtnLabel = new();
    private readonly CachedLabel<(string TitleId, string RealmCode, int Version)> _identity = new();
    private readonly CachedLabel<(ulong Power, int Version)> _smText = new();
    private readonly CachedLabel<(int Level, int Version)> _levelText = new();
    private readonly CachedLabel<(ulong Potential, int Version)> _tnText = new();
    private readonly CachedText _pointsBadge = new();
    private readonly CachedLabel<ulong> _pointsExact = new();
    private readonly CachedLabel<ulong>[] _costExact = CachedLabel<ulong>.Rows(VisibleAttributeRows);
    private readonly CachedLabel<(string Name, uint Points, uint MaxSteps, bool Previewing)>[] _attributeRows = CachedLabel<(string Name, uint Points, uint MaxSteps, bool Previewing)>.Rows(VisibleAttributeRows);
    private readonly CachedLabel<(string Cost, int Version)>[] _costLabels = CachedLabel<(string Cost, int Version)>.Rows(VisibleAttributeRows);
    private readonly CachedLabel<(string RealmCode, ulong MinPower, int Version)>[] _realmLockLabels = CachedLabel<(string RealmCode, ulong MinPower, int Version)>.Rows(VisibleAttributeRows);
    private int _scrollOffset;

    public PrimaryAttributeId? UpgradePopupAttribute => _popup.ActiveAttribute;

    public bool IsRespecPopupOpen => _respecPopup.IsOpen;

    internal int ScrollOffset => _scrollOffset;

    public void OpenUpgradePopup(PrimaryAttributeId attribute)
    {
        _respecPopup.Close();
        _popup.Open(attribute);
    }

    public void CloseUpgradePopup() => _popup.Close();

    public void OpenRespecPopup()
    {
        _popup.Close();
        _respecPopup.Open();
    }

    public void CloseRespecPopup() => _respecPopup.Close();

    public void Scroll(int delta)
    {
        if (this.UpgradePopupAttribute is not null || this.IsRespecPopupOpen || s_maxScrollOffset == 0)
        {
            return;
        }

        _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, s_maxScrollOffset);
    }

    public bool TryHandleScrollbarClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (this.UpgradePopupAttribute is not null || this.IsRespecPopupOpen || s_maxScrollOffset == 0)
        {
            return false;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF track = GetScrollbarTrackRect(in layout);
        if (!track.Contains(mousePos))
        {
            return false;
        }

        float ratio = Math.Clamp((mousePos.Y - track.Y) / MathF.Max(1f, track.Height), 0f, 1f);
        _scrollOffset = Math.Clamp((int)MathF.Round(ratio * s_maxScrollOffset), 0, s_maxScrollOffset);
        return true;
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    /// <summary>Whether <paramref name="mousePos"/> is on the frame's close cross.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale).Contains(mousePos);
    }

    /// <summary>
    /// Whether one more step is kept from the player by something they lack (Potential, or a higher power realm), which
    /// the row then marks with a glyph. A step at the attribute's final cap lacks nothing.
    /// </summary>
    internal static bool LacksRequirement(ProgressionConfig cfg, PrimaryAttributeId attr, uint steps, ulong power, ulong potential) =>
        cfg.GetRemainingSteps(attr, steps, power) == 0U
            ? cfg.ResolveRequiredRealmForMoreSteps(attr, steps, power) is not null
            : potential < cfg.GetAttributeCost(attr).ComputeBatchCost(steps, 1);

    public bool TryHitTestBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestRespecButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return GetRespecButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestRespecPopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out bool confirmed)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return _respecPopup.TryHitTest(mousePos, world, in layout, out confirmed);
    }

    public bool TryHitTestStatPlusButton(Vector2 mousePos, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        for (int row = 0; row < VisibleAttributeRows; row++)
        {
            int attrIdx = _scrollOffset + row;
            if (attrIdx >= CharacterStatsPreview.Attributes.Length)
            {
                break;
            }

            if (GetStatPlusRect(in layout, row).Contains(mousePos))
            {
                attribute = CharacterStatsPreview.Attributes[attrIdx];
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
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        bool popupActive = this.UpgradePopupAttribute is not null || this.IsRespecPopupOpen;
        Vector2? mouse = popupActive ? null : mouseScreenPos;
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, layout.Scale);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown), layout.Scale);
        PlayerModalTabs.DrawBackToInventorySkin(spriteBatch, skin, in layout, mouse, pointerDown);

        RectangleF respecBtn = GetRespecButtonRect(in layout);
        bool hasSpentSteps = RespecConfirmPopupWidget.HasAllocatedSteps(world);
        UiButtonState respecState = UiButton.Resolve(in respecBtn, mouse, pointerDown, hasSpentSteps);
        UiButton.Draw(spriteBatch, skin, in respecBtn, UiButtonKind.Secondary, respecState);

        RectangleF leftCard = GetLeftCardRect(in layout);
        RectangleF rightCard = GetRightCardRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in leftCard);
        UiSurface.DrawCard(spriteBatch, skin, in rightCard);

        RectangleF statsBox = GetStatsRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in statsBox);

        ProgressionConfig? cfg = world.Progression?.Current;
        ulong playerPower = world.LocalPlayerPower;
        PrimaryAttributeId? hovered = null;
        for (int row = 0; row < VisibleAttributeRows; row++)
        {
            int attrIdx = _scrollOffset + row;
            if (attrIdx >= CharacterStatsPreview.Attributes.Length)
            {
                break;
            }

            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[attrIdx];
            AttributeCostConfig? costCurve = cfg?.GetAttributeCost(attr);
            uint curSteps = world.GetAttributePoints(attr);
            bool isMaxed = cfg is not null && cfg.GetRemainingSteps(attr, curSteps, playerPower) == 0U;
            ulong cost1 = !isMaxed && costCurve is not null ? costCurve.ComputeBatchCost(curSteps, 1) : ulong.MaxValue;
            bool canAfford = !isMaxed && costCurve is not null && world.LocalPlayerPotential >= cost1;
            RectangleF rowBox = GetStatRowRect(in layout, row);
            RectangleF plusRect = GetStatPlusRect(in layout, row);
            bool hoverPlus = !popupActive && mouseScreenPos.HasValue && plusRect.Contains(mouseScreenPos.Value);
            if (hoverPlus && !isMaxed)
            {
                hovered = attr;
            }

            UiRow.Draw(spriteBatch, skin, in rowBox, hoverPlus && canAfford);
            UiButton.Draw(spriteBatch, skin, in plusRect, UiButtonKind.Primary, UiButton.Resolve(in plusRect, mouse, pointerDown, canAfford));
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
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF rightCard = GetRightCardRect(in layout);
        _popup.DrawOverlay(spriteBatch, geometryBatch, skin, fonts, in screenProj, in layout, in rightCard, world, mouseScreenPos, pointerDown);
        _respecPopup.DrawOverlay(spriteBatch, geometryBatch, skin, fonts, in screenProj, in layout, world, mouseScreenPos, pointerDown);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, s);
        PlayerModalTabs.DrawBackToInventoryGeometry(batch, in layout);
        ProgressionConfig? cfg = world.Progression?.Current;
        ulong playerPower = world.LocalPlayerPower;
        for (int row = 0; row < VisibleAttributeRows; row++)
        {
            int attrIdx = _scrollOffset + row;
            if (attrIdx >= CharacterStatsPreview.Attributes.Length)
            {
                break;
            }

            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[attrIdx];
            AttributeCostConfig? costCurve = cfg?.GetAttributeCost(attr);
            uint curSteps = world.GetAttributePoints(attr);
            bool isMaxed = cfg is not null && cfg.GetRemainingSteps(attr, curSteps, playerPower) == 0U;
            ulong cost1 = !isMaxed && costCurve is not null ? costCurve.ComputeBatchCost(curSteps, 1) : ulong.MaxValue;
            ColorRgba plusColor = !isMaxed && costCurve is not null && world.LocalPlayerPotential >= cost1
                ? UiPalette.TextPrimary
                : UiPalette.TextDisabled;
            RectangleF plus = GetStatPlusRect(in layout, row);
            UiGlyphs.DrawPlus(batch, in plus, plusColor);
            if (cfg is not null && LacksRequirement(cfg, attr, curSteps, playerPower, world.LocalPlayerPotential))
            {
                float mark = MathF.Round(12f * s);
                UiGlyphs.DrawLacking(batch, new RectangleF(plus.Right - mark, plus.Bottom - mark, mark, mark));
            }
        }

        if (s_maxScrollOffset > 0)
        {
            batch.FillRectangle(GetScrollbarTrackRect(in layout), UiPalette.GaugeTrack);
            batch.FillRectangle(GetScrollbarThumbRect(in layout, _scrollOffset), UiPalette.Ember);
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
                    UiPalette.Hairline);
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

        RectangleF respecBtn = GetRespecButtonRect(in layout);
        UiWindowFrame.DrawTitle(spriteBatch, uiFont, GameText.Get("character.title"), layout.ContentX, layout.Oy, respecBtn.X - layout.ContentX - MathF.Round(8f * s), s);
        PlayerModalTabs.DrawBackToInventoryText(spriteBatch, uiFont, in layout);

        bool hasSpentSteps = RespecConfirmPopupWidget.HasAllocatedSteps(world);
        int elixirCount = RespecConfirmPopupWidget.CountBackpackElixirs(world);
        string respecText = _respecBtnLabel.Get(
            (world.IsLocalPlayerCreative, elixirCount, GameText.Current.Version),
            static k => k.Creative
                ? GameText.Get("character.respec_button_free")
                : GameText.Format("character.respec_button", new TextArg("count", k.Count)));
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            uiFont,
            respecText,
            in respecBtn,
            respecBtn.Width - MathF.Round(10f * s),
            hasSpentSteps ? (world.IsLocalPlayerCreative || elixirCount > 0 ? UiPalette.TextWarm : UiPalette.TextPrimary) : UiPalette.TextDisabled,
            black,
            ts);

        // Left card: Hero + Realm title (line 1), Exact SM (line 2), Exact TN (line 3), then derived stats
        RectangleF leftCard = GetLeftCardRect(in layout);
        float idPad = MathF.Round(10f * s);
        float idW = leftCard.Width - (idPad * 2f);
        string heroName = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        Carbon.Progression.Config.PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        byte realmTier = realm?.Tier ?? 1;
        string realmCode = realm?.Code ?? "forsaken_stray";
        // ADR-108 D4: a chosen title takes the realm's place.
        string realmName = _identity.Get(
            (world.Achievements.TitleId, realmCode, GameText.Current.Version),
            static k => k.TitleId.Length > 0 ? AchievementText.Title(k.TitleId) : GameText.PowerRealmName(k.RealmCode));
        float nameScale = uiFont.MeasureString(heroName, scale: ts).Width + uiFont.MeasureString(" · ", scale: ts).Width + uiFont.MeasureString(realmName, scale: ts).Width > idW
            ? UiMetrics.CaptionScale
            : ts;
        float heroW = uiFont.MeasureString(heroName, scale: nameScale).Width;
        float sepW = uiFont.MeasureString(" · ", scale: nameScale).Width;
        float titleW = uiFont.MeasureString(realmName, scale: nameScale).Width;
        float nameW = HeroNameWidth(heroW, sepW, titleW, idW);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            heroName,
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(8f * s)),
            nameW,
            UiPalette.TextWarm,
            black,
            nameScale);
        float realmX = leftCard.X + idPad + nameW;
        spriteBatch.DrawOutlinedString(
            uiFont,
            " · ",
            new Vector2(realmX, leftCard.Y + MathF.Round(8f * s)),
            UiPalette.TextMuted,
            black,
            1,
            nameScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            realmName,
            new Vector2(realmX + sepW, leftCard.Y + MathF.Round(8f * s)),
            MathF.Max(20f, leftCard.Right - idPad - realmX - sepW),
            PowerRealmPalette.Accent(realmTier),
            black,
            nameScale);

        string smLine = _smText.Get(
            (world.LocalPlayerPower, GameText.Current.Version),
            static k => GameText.Format(
                "character.power_exact",
                new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(k.Power))));
        // The level a "reach level N" quest asks for, beside Power.
        string levelText = this.LevelText(_preview.Level);
        float levelW = uiFont.MeasureString(levelText, scale: ts).Width;
        spriteBatch.DrawOutlinedString(
            uiFont,
            levelText,
            new Vector2(leftCard.Right - idPad - levelW, leftCard.Y + MathF.Round(30f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            numericFont,
            smLine,
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(30f * s)),
            idW - levelW - UiMetrics.Space2,
            UiPalette.TextPrimary,
            black,
            ts);

        string tnText = _tnText.Get(
            (world.LocalPlayerPotential, GameText.Current.Version),
            static k => GameText.Format(
                "character.potential_exact",
                new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(k.Potential))));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            numericFont,
            tnText,
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(50f * s)),
            idW,
            s_previewText,
            black,
            ts);

        this.DrawDerivedStatsText(spriteBatch, uiFont, numericFont, in layout);

        // Right card: Attributes + spendable TN readout
        RectangleF rightCard = GetRightCardRect(in layout);
        ulong tn = world.LocalPlayerPotential;
        float rPad = MathF.Round(12f * s);
        string pointsText = _pointsBadge.Format("character.tn_badge", new TextArg("tn", _pointsExact.Get(tn, static v => Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(v))));
        float pointsW = numericFont.MeasureString(pointsText, scale: ts).Width;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            GameText.Get("character.attributes"),
            new Vector2(rightCard.X + rPad, rightCard.Y + MathF.Round(12f * s)),
            rightCard.Width - pointsW - (rPad * 2f) - UiMetrics.Space2,
            UiPalette.TextWarm,
            black,
            UiMetrics.TitleScale);
        spriteBatch.DrawOutlinedString(
            numericFont,
            pointsText,
            new Vector2(rightCard.Right - rPad - pointsW, rightCard.Y + MathF.Round(15f * s)),
            tn >= 100UL ? s_previewText : UiPalette.TextMuted,
            black,
            1,
            ts);

        ProgressionConfig? cfg = world.Progression?.Current;
        ulong playerPower = world.LocalPlayerPower;
        float textPadX = MathF.Round(10f * s);
        for (int row = 0; row < VisibleAttributeRows; row++)
        {
            int attrIdx = _scrollOffset + row;
            if (attrIdx >= CharacterStatsPreview.Attributes.Length)
            {
                break;
            }

            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[attrIdx];
            uint curSteps = world.GetAttributePoints(attr);
            uint maxSteps = cfg?.GetEffectiveMaxSteps(attr, playerPower) ?? 0U;
            bool isMaxed = cfg is not null && cfg.GetRemainingSteps(attr, curSteps, playerPower) == 0U;
            RectangleF rowRect = GetStatRowRect(in layout, row);
            bool previewing = !isMaxed && _preview.PreviewAttribute == attr;
            ColorRgba titleColor = isMaxed ? UiPalette.TextWarm : (previewing ? s_previewText : UiPalette.TextPrimary);
            spriteBatch.DrawOutlinedString(
                numericFont,
                _attributeRows[row].Get(
                    (CharacterStatsPreview.NameOf(attr), curSteps, maxSteps, previewing),
                    static k => FormatAttributeHeader(k.Name, k.Points, k.MaxSteps, k.Previewing)),
                new Vector2(rowRect.X + textPadX, rowRect.Y + MathF.Round(7f * s)),
                titleColor,
                black,
                1,
                ts);
        }

        BitmapFont captionFont = fonts.Caption;
        float captionScale = MathF.Max(1f, ts);
        for (int row = 0; row < VisibleAttributeRows; row++)
        {
            int attrIdx = _scrollOffset + row;
            if (attrIdx >= CharacterStatsPreview.Attributes.Length)
            {
                break;
            }

            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[attrIdx];
            AttributeCostConfig? costCurve = cfg?.GetAttributeCost(attr);
            RectangleF rowRect = GetStatRowRect(in layout, row);
            RectangleF plusRect = GetStatPlusRect(in layout, row);
            uint curSteps = world.GetAttributePoints(attr);
            bool isMaxed = cfg is not null && cfg.GetRemainingSteps(attr, curSteps, playerPower) == 0U;
            string suffixStr;
            ColorRgba subtitleColor = UiPalette.TextMuted;
            if (isMaxed)
            {
                Carbon.Progression.Config.PowerRealmTierConfig? reqRealm = cfg!.ResolveRequiredRealmForMoreSteps(attr, curSteps, playerPower);
                if (reqRealm is not null)
                {
                    suffixStr = _realmLockLabels[row].Get(
                        (reqRealm.Code, reqRealm.MinPower, GameText.Current.Version),
                        static k => GameText.Format(
                            "character.attr_need_realm",
                            new TextArg("realm", GameText.PowerRealmName(k.RealmCode)),
                            new TextArg("sm", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(k.MinPower))));
                    subtitleColor = PowerRealmPalette.Accent(reqRealm.Tier);
                }
                else
                {
                    suffixStr = GameText.Get("character.attr_maxed");
                    subtitleColor = UiPalette.TextWarm;
                }
            }
            else
            {
                ulong cost1 = costCurve?.ComputeBatchCost(curSteps, 1) ?? 0UL;
                suffixStr = _costLabels[row].Get(
                    (_costExact[row].Get(cost1, static v => Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(v)), GameText.Current.Version),
                    static k => "· " + GameText.Format("character.tn_cost", new TextArg("tn", k.Cost)));
            }

            float textW = plusRect.X - rowRect.X - MathF.Round(12f * s);
            Vector2 descAt = new(rowRect.X + textPadX, rowRect.Y + MathF.Round(29f * s));
            // At a cap only the reason matters, and it needs the whole width.
            float descW = textW;
            if (!isMaxed)
            {
                // The price is read whole; what one point gives takes the room that is left.
                float costW = captionFont.MeasureString(suffixStr, scale: captionScale).Width;
                (descW, float costX) = SplitCostLine(captionFont, _preview.DescribePerPoint(attr), textW, costW, captionScale);
                spriteBatch.DrawOutlinedString(captionFont, suffixStr, new Vector2(descAt.X + costX, descAt.Y), subtitleColor, black, 1, captionScale);
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                captionFont,
                isMaxed ? suffixStr : _preview.DescribePerPoint(attr),
                descAt,
                descW,
                subtitleColor,
                black,
                captionScale);
        }
    }

    /// <summary>Width the price line of an attribute row has, from the card's left padding to its + button.</summary>
    internal static float CostLineWidth(in PlayerModalLayout layout) =>
        GetStatPlusRect(in layout, 0).X - GetStatRowRect(in layout, 0).X - MathF.Round(12f * layout.Scale);

    /// <summary>
    /// Shares the price line of an attribute row: <paramref name="costWidth"/> is kept whole, the words before it get
    /// the rest, and the price starts where they end.
    /// </summary>
    internal static (float WordsWidth, float CostX) SplitCostLine(BitmapFont font, string words, float width, float costWidth, float scale)
    {
        float gap = MathF.Round(font.MeasureString(" ", scale: scale).Width);
        float room = MathF.Max(0f, width - costWidth - gap);
        float shown = MathF.Min(room, font.MeasureString(words, scale: scale).Width);
        return (room, shown + gap);
    }

    internal static RectangleF GetBackToInventoryButtonRectForTesting(in PlayerModalLayout layout) =>
        PlayerModalTabs.GetBackToInventoryButtonRect(in layout);

    internal static RectangleF GetRespecButtonRectForTesting(in PlayerModalLayout layout) =>
        GetRespecButtonRect(in layout);

    internal static RectangleF GetRespecButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF backBtn = PlayerModalTabs.GetBackToInventoryButtonRect(in layout);
        float w = MathF.Round(116f * s);
        float gap = MathF.Round(8f * s);
        return new RectangleF(backBtn.X - gap - w, backBtn.Y, w, backBtn.Height);
    }

    /// <summary>The width of the own name on the identity line: the title is read whole, so the name is what gives way.</summary>
    internal static float HeroNameWidth(float nameWidth, float separatorWidth, float titleWidth, float lineWidth) =>
        MathF.Min(nameWidth, MathF.Max(0f, lineWidth - separatorWidth - titleWidth));

    private static RectangleF GetLeftCardRect(in PlayerModalLayout layout)
    {
        float leftW = MathF.Round(248f * layout.Scale);
        return new RectangleF(layout.ContentX, layout.ContentY, leftW, layout.ContentH);
    }

    internal static RectangleF GetRightCardRect(in PlayerModalLayout layout)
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

    internal static RectangleF GetStatPlusRectForTesting(in PlayerModalLayout layout, int visibleRow) =>
        GetStatPlusRect(in layout, visibleRow);

    private static string FormatAttributeHeader(string name, uint points, uint maxSteps, bool previewing)
    {
        if (maxSteps == 0U)
        {
            return $"{name}  {points}{(previewing ? " > " + (points + 1U).ToString(CultureInfo.InvariantCulture) : string.Empty)}";
        }

        return previewing
            ? $"{name}  {points}/{maxSteps} > {points + 1U}/{maxSteps}"
            : $"{name}  {points}/{maxSteps}";
    }

    private static RectangleF GetStatRowRect(in PlayerModalLayout layout, int rowIndex)
    {
        float s = layout.Scale;
        RectangleF rightCard = GetRightCardRect(in layout);
        float pad = MathF.Round(12f * s);
        float scrollReserve = s_maxScrollOffset > 0 ? MathF.Round(10f * s) : 0f;
        return new RectangleF(
            rightCard.X + pad,
            rightCard.Y + MathF.Round(44f * s) + (rowIndex * MathF.Round(63f * s)),
            rightCard.Width - (pad * 2f) - scrollReserve,
            MathF.Round(57f * s));
    }

    private static RectangleF GetScrollbarTrackRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightCard = GetRightCardRect(in layout);
        float trackW = MathF.Round(5f * s);
        float top = rightCard.Y + MathF.Round(44f * s);
        float bottom = top + ((VisibleAttributeRows - 1) * MathF.Round(63f * s)) + MathF.Round(57f * s);
        return new RectangleF(rightCard.Right - MathF.Round(10f * s) - trackW, top, trackW, bottom - top);
    }

    private static RectangleF GetScrollbarThumbRect(in PlayerModalLayout layout, int scrollOffset)
    {
        RectangleF track = GetScrollbarTrackRect(in layout);
        float thumbH = MathF.Max(MathF.Round(24f * layout.Scale), track.Height * (VisibleAttributeRows / (float)CharacterStatsPreview.Attributes.Length));
        float travel = MathF.Max(0f, track.Height - thumbH);
        float ratio = s_maxScrollOffset > 0 ? scrollOffset / (float)s_maxScrollOffset : 0f;
        return new RectangleF(track.X, track.Y + (travel * ratio), track.Width, thumbH);
    }

    internal static RectangleF GetStatPlusRect(in PlayerModalLayout layout, int rowIndex)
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

    /// <summary>Gets the level line of the sheet, formatted again only when it changes.</summary>
    internal string LevelText(int level) => _levelText.Get(
        (level, GameText.Current.Version),
        static k => GameText.Format("character.level", new TextArg("level", k.Level)));
}
