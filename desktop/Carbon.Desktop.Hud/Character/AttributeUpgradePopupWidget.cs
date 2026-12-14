// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// 3-choice (+1 / +10 / +100) attribute upgrade popup rendered in a dedicated top-overlay pass above
/// <see cref="CharacterSheetModalWidget"/> so underlying rows and <c>+</c> glyphs never bleed through (SRP / ADR-080).
/// </summary>
internal sealed class AttributeUpgradePopupWidget
{
    private const int MaxChoices = 3;
    private static readonly ColorRgba s_scrimColor = new(6, 8, 14, 178);

    private readonly CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>[] _labels =
        CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>.Rows(MaxChoices);

    public PrimaryAttributeId? ActiveAttribute { get; private set; }

    public void Open(PrimaryAttributeId attribute) => this.ActiveAttribute = attribute;

    public void Close() => this.ActiveAttribute = null;

    /// <summary>
    /// Resolves up to 3 batch-upgrade choices for <paramref name="costCurve"/> at <paramref name="currentSteps"/>:
    /// <c>[1, 10, 100]</c> for uncapped stats, or cap-clamped <c>[1, 5, remaining]</c> for capped special stats.
    /// </summary>
    internal static int ResolveChoices(AttributeCostConfig costCurve, uint currentSteps, Span<ushort> destination)
    {
        uint remaining = costCurve.GetRemainingSteps(currentSteps);
        if (remaining == 0U || destination.IsEmpty)
        {
            return 0;
        }

        if (!costCurve.IsCapped)
        {
            int n = Math.Min(3, destination.Length);
            if (n >= 1)
            {
                destination[0] = 1;
            }

            if (n >= 2)
            {
                destination[1] = 10;
            }

            if (n >= 3)
            {
                destination[2] = 100;
            }

            return n;
        }

        int count = 0;
        destination[count++] = 1;
        if (count < destination.Length)
        {
            ushort c2 = (ushort)Math.Min(5U, remaining);
            if (c2 > destination[count - 1])
            {
                destination[count++] = c2;
            }
        }

        if (count < destination.Length)
        {
            ushort c3 = (ushort)Math.Min(remaining, 1000U);
            if (c3 > destination[count - 1])
            {
                destination[count++] = c3;
            }
        }

        return count;
    }

    public bool TryHitTestChoice(
        Vector2 mousePos,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        in RectangleF rightCard,
        out PrimaryAttributeId attribute,
        out ushort amount)
    {
        attribute = PrimaryAttributeId.MaxHealth;
        amount = 0;
        if (this.ActiveAttribute is not PrimaryAttributeId attr)
        {
            return false;
        }

        ProgressionConfig? cfg = world.Progression?.Current;
        uint curSteps = world.GetAttributePoints(attr);
        Span<ushort> choices = stackalloc ushort[MaxChoices];
        int choiceCount = cfg is not null ? ResolveChoices(cfg.GetAttributeCost(attr), curSteps, choices) : 0;
        if (choiceCount == 0)
        {
            this.ActiveAttribute = null;
            return true;
        }

        RectangleF popupRect = GetPopupRect(in rightCard, layout.Scale, choiceCount);
        if (!popupRect.Contains(mousePos))
        {
            this.ActiveAttribute = null;
            return true;
        }

        AttributeCostConfig costCurve = cfg!.GetAttributeCost(attr);
        for (int i = 0; i < choiceCount; i++)
        {
            if (GetChoiceRect(in popupRect, i, layout.Scale).Contains(mousePos))
            {
                ushort steps = choices[i];
                ulong cost = costCurve.ComputeBatchCost(curSteps, steps);
                if (world.LocalPlayerPotential >= cost)
                {
                    attribute = attr;
                    amount = steps;
                    this.ActiveAttribute = null;
                }

                return true;
            }
        }

        return true;
    }

    public void DrawOverlay(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        in Matrix4x4 screenProj,
        in PlayerModalLayout layout,
        in RectangleF rightCard,
        IWorldReadModel world,
        Vector2? mouseScreenPos)
    {
        if (this.ActiveAttribute is not PrimaryAttributeId popupAttr || world.Progression?.Current is not { } cfg)
        {
            return;
        }

        AttributeCostConfig costCurve = cfg.GetAttributeCost(popupAttr);
        uint curSteps = world.GetAttributePoints(popupAttr);
        Span<ushort> choices = stackalloc ushort[MaxChoices];
        int choiceCount = ResolveChoices(costCurve, curSteps, choices);
        if (choiceCount == 0)
        {
            this.ActiveAttribute = null;
            return;
        }

        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF popupRect = GetPopupRect(in rightCard, s, choiceCount);

        // Pass 1 (Geometry): dim the underlying sheet so rows/+ buttons never compete visually.
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s_scrimColor);
        geometryBatch.End();

        // Pass 2 (Skin): opaque popup frame + choice buttons.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, in popupRect, UiPalette.BorderActive, bodyAlpha: 255);
        ulong tn = world.LocalPlayerPotential;
        for (int i = 0; i < choiceCount; i++)
        {
            RectangleF btn = GetChoiceRect(in popupRect, i, s);
            ulong cost = costCurve.ComputeBatchCost(curSteps, choices[i]);
            bool ok = tn >= cost;
            bool hov = ok && mouseScreenPos.HasValue && btn.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in btn,
                ok ? (hov ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                ok ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        spriteBatch.End();

        // Pass 3 (Text): attribute header + choice labels.
        BitmapFont uiFont = fonts.Ui;
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        spriteBatch.DrawOutlinedString(
            uiFont,
            CharacterStatsPreview.NameOf(popupAttr),
            new Vector2(popupRect.X + MathF.Round(14f * s), popupRect.Y + MathF.Round(12f * s)),
            UiPalette.TextWarm,
            black,
            1,
            layout.TitleScale);

        for (int i = 0; i < choiceCount; i++)
        {
            ushort steps = choices[i];
            ulong cost = costCurve.ComputeBatchCost(curSteps, steps);
            bool ok = tn >= cost;
            RectangleF btn = GetChoiceRect(in popupRect, i, s);
            string gainStr = FormatStepGain(popupAttr, cfg, steps);
            string choiceText = _labels[i].Get(
                (popupAttr, steps, cost, ok, GameText.Current.Version),
                _ => GameText.Format(
                    "character.tn_cost_choice",
                    new TextArg("gain", gainStr),
                    new TextArg("tn", PowerNumberFormatter.FormatCompact(cost))));
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                uiFont,
                choiceText,
                in btn,
                btn.Width - MathF.Round(12f * s),
                ok ? UiPalette.TextPrimary : UiPalette.TextDisabled,
                black,
                ts);
        }

        spriteBatch.End();
    }

    internal static RectangleF GetPopupRect(in RectangleF rightCard, float s, int choiceCount = MaxChoices)
    {
        int clamped = Math.Clamp(choiceCount, 1, MaxChoices);
        float w = MathF.Round(268f * s);
        float h = MathF.Round((54f + (clamped * 42f)) * s);
        return new RectangleF(
            rightCard.X + MathF.Floor((rightCard.Width - w) * 0.5f),
            rightCard.Y + MathF.Floor((rightCard.Height - h) * 0.5f),
            w,
            h);
    }

    internal static RectangleF GetChoiceRect(in RectangleF popupRect, int index, float s)
    {
        float pad = MathF.Round(14f * s);
        float btnH = MathF.Round(36f * s);
        float gap = MathF.Round(6f * s);
        return new RectangleF(
            popupRect.X + pad,
            popupRect.Y + MathF.Round(46f * s) + (index * (btnH + gap)),
            popupRect.Width - (pad * 2f),
            btnH);
    }

    private static string FormatStepGain(PrimaryAttributeId attr, ProgressionConfig cfg, ushort steps)
    {
        Carbon.Progression.Characters.StatBlock? eff = cfg.Attributes.Get(attr);
        return eff is null ? $"+{steps}" : CharacterStatsPreview.Describe(eff, steps);
    }
}
