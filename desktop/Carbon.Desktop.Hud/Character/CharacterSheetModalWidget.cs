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
using Carbon.Graphics.Fonts.Layout;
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
    private readonly CachedText _levelText = new();
    private readonly CachedLabel<(string Hero, string Level, HeroArchetypeClass Class, int Version)> _identity = new();
    private readonly CachedLabel<(ulong Xp, ulong Next, int Version)> _xpText = new();
    private readonly CachedText _pointsBadge = new();
    private readonly CachedLabel<(string Name, int Points, bool Previewing)>[] _attributeRows = CachedLabel<(string Name, int Points, bool Previewing)>.Rows(CharacterStatsPreview.Attributes.Length);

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

        attribute = PrimaryAttributeId.Vitality;
        return false;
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

        PrimaryAttributeId? hovered = null;
        bool hasAp = world.LocalUnspentStatPoints > 0;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            RectangleF rowBox = GetStatRowRect(in layout, i);
            RectangleF plusRect = GetStatPlusRect(in layout, i);
            bool hoverPlus = mouseScreenPos.HasValue && plusRect.Contains(mouseScreenPos.Value);
            if (hoverPlus)
            {
                hovered = CharacterStatsPreview.Attributes[i];
            }

            skin.DrawInset(spriteBatch, in rowBox, hoverPlus && hasAp ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.BorderSubtle);
            skin.DrawButton(
                spriteBatch,
                in plusRect,
                hasAp ? (hoverPlus ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                hasAp ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        // Refresh preview once per frame here so the subsequent text pass sees matching numbers.
        _ = _preview.Update(world, world, world.Progression?.Current, hovered);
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
        ColorRgba plusColor = world.LocalUnspentStatPoints > 0 ? UiPalette.TextPrimary : UiPalette.TextDisabled;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            UiGlyphs.DrawPlus(batch, GetStatPlusRect(in layout, i), plusColor);
        }

        // XP meter under the top identity strip
        RectangleF xpTrack = GetXpTrackRect(in layout);
        float xpRatio = Math.Clamp(world.LocalPlayerExperience / MathF.Max(1f, world.LocalPlayerXpToNext), 0f, 1f);
        batch.FillRectangle(xpTrack, UiPalette.SlotFill);
        if (xpRatio > 0.004f)
        {
            batch.FillRectangle(new RectangleF(xpTrack.X, xpTrack.Y, xpTrack.Width * xpRatio, xpTrack.Height), UiPalette.XpFill);
        }

        batch.DrawRectangle(xpTrack, UiPalette.BorderSubtle, 1f);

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

        // Left card: compact identity + XP readout + single-column derived stats
        RectangleF leftCard = GetLeftCardRect(in layout);
        float idPad = MathF.Round(10f * s);
        float idW = leftCard.Width - (idPad * 2f);
        string heroName = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        string levelText = _levelText.Format("hud.level", new TextArg("level", world.LocalPlayerLevel));
        string identity = _identity.Get(
            (heroName, levelText, world.LocalPlayerClass, GameText.Current.Version),
            static k => k.Class == HeroArchetypeClass.None
                ? $"{k.Hero} · {k.Level}"
                : $"{k.Hero} · {GameText.ClassName(k.Class)} · {k.Level}");
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, identity, idW, ts),
            new Vector2(leftCard.X + idPad, leftCard.Y + MathF.Round(10f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);

        RectangleF xpTrack = GetXpTrackRect(in layout);
        string xpText = _xpText.Get(
            (world.LocalPlayerExperience, world.LocalPlayerXpToNext, GameText.Current.Version),
            static k => GameText.Format(
                "character.xp",
                new TextArg("xp", k.Xp.ToString("N0", CultureInfo.InvariantCulture)),
                new TextArg("next", k.Next.ToString("N0", CultureInfo.InvariantCulture))));
        spriteBatch.DrawOutlinedString(
            numericFont,
            NineSliceUiSkin.TruncateToWidth(numericFont, xpText, idW, ts),
            new Vector2(xpTrack.X, xpTrack.Bottom + MathF.Round(3f * s)),
            UiPalette.TextMuted,
            black,
            1,
            ts);

        this.DrawDerivedStatsText(spriteBatch, uiFont, numericFont, in layout);

        // Right card: Attributes + single unspent-point readout (no bottom hint)
        RectangleF rightCard = GetRightCardRect(in layout);
        ushort unspentAp = world.LocalUnspentStatPoints;
        float rPad = MathF.Round(12f * s);
        spriteBatch.DrawOutlinedString(
            uiFont,
            GameText.Get("character.attributes"),
            new Vector2(rightCard.X + rPad, rightCard.Y + MathF.Round(12f * s)),
            UiPalette.TextWarm,
            black,
            1,
            layout.TitleScale);

        string pointsText = _pointsBadge.Format("character.points_badge", new TextArg("count", unspentAp));
        float pointsW = numericFont.MeasureString(pointsText, scale: ts).Width;
        spriteBatch.DrawOutlinedString(
            numericFont,
            pointsText,
            new Vector2(rightCard.Right - rPad - pointsW, rightCard.Y + MathF.Round(15f * s)),
            unspentAp > 0 ? s_previewText : UiPalette.TextMuted,
            black,
            1,
            ts);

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
                new Vector2(rowRect.X + textPadX, rowRect.Y + MathF.Round(9f * s)),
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
            float textW = plusRect.X - rowRect.X - MathF.Round(12f * s);
            TextLayoutOptions descWrap = new(textW, wordWrap: true);
            spriteBatch.DrawOutlinedString(
                captionFont,
                _preview.DescribePerPoint(attr),
                new Vector2(rowRect.X + textPadX, rowRect.Y + MathF.Round(32f * s)),
                in descWrap,
                UiPalette.TextMuted,
                black,
                1,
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

    private static RectangleF GetXpTrackRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF left = GetLeftCardRect(in layout);
        float pad = MathF.Round(10f * s);
        return new RectangleF(left.X + pad, left.Y + MathF.Round(34f * s), left.Width - (pad * 2f), MathF.Max(7f, MathF.Round(8f * s)));
    }

    private static RectangleF GetStatsRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF left = GetLeftCardRect(in layout);
        float pad = MathF.Round(8f * s);
        float top = left.Y + MathF.Round(68f * s);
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
            rightCard.Y + MathF.Round(46f * s) + (rowIndex * MathF.Round(76f * s)),
            rightCard.Width - (pad * 2f),
            MathF.Round(68f * s));
    }

    private static RectangleF GetStatPlusRect(in PlayerModalLayout layout, int rowIndex)
    {
        float s = layout.Scale;
        RectangleF row = GetStatRowRect(in layout, rowIndex);
        float btn = MathF.Round(36f * s);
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
