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
    internal const int MaxChoices = 3;

    /// <summary>Text scale of a choice button's two lines.</summary>
    internal const float ChoiceTextScale = UiMetrics.CaptionScale;
    private static readonly ColorRgba s_scrimColor = new(6, 8, 14, 178);

    private readonly CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>[] _labels =
        CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>.Rows(MaxChoices);

    private readonly CachedLabel<(PrimaryAttributeId Attr, ProgressionConfig Config, ushort Steps, int Version)>[] _gains =
        CachedLabel<(PrimaryAttributeId Attr, ProgressionConfig Config, ushort Steps, int Version)>.Rows(MaxChoices);

    public PrimaryAttributeId? ActiveAttribute { get; private set; }

    public void Open(PrimaryAttributeId attribute) => this.ActiveAttribute = attribute;

    public void Close() => this.ActiveAttribute = null;

    /// <summary>
    /// Resolves up to 3 batch-upgrade choices for <paramref name="attribute"/> at <paramref name="currentSteps"/>
    /// and <paramref name="playerPower"/>, clamped to remaining steps before the effective realm/attribute cap.
    /// </summary>
    internal static int ResolveChoices(
        ProgressionConfig config,
        PrimaryAttributeId attribute,
        uint currentSteps,
        ulong playerPower,
        Span<ushort> destination)
    {
        uint remaining = config.GetRemainingSteps(attribute, currentSteps, playerPower);
        if (remaining == 0U || destination.IsEmpty)
        {
            return 0;
        }

        AttributeCostConfig costCurve = config.GetAttributeCost(attribute);
        uint maxChoice = Math.Min(remaining, 1000U);
        ushort c1 = (ushort)Math.Min(1U, maxChoice);
        ushort c2 = (ushort)Math.Min(costCurve.IsCapped ? 5U : 10U, maxChoice);
        ushort c3 = (ushort)Math.Min(costCurve.IsCapped ? remaining : 100U, maxChoice);

        int count = 0;
        destination[count++] = c1;
        if (count < destination.Length && c2 > destination[count - 1])
        {
            destination[count++] = c2;
        }

        if (count < destination.Length && c3 > destination[count - 1])
        {
            destination[count++] = c3;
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
        int choiceCount = cfg is not null ? ResolveChoices(cfg, attr, curSteps, world.LocalPlayerPower, choices) : 0;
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
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        if (this.ActiveAttribute is not PrimaryAttributeId popupAttr || world.Progression?.Current is not { } cfg)
        {
            return;
        }

        AttributeCostConfig costCurve = cfg.GetAttributeCost(popupAttr);
        uint curSteps = world.GetAttributePoints(popupAttr);
        Span<ushort> choices = stackalloc ushort[MaxChoices];
        int choiceCount = ResolveChoices(cfg, popupAttr, curSteps, world.LocalPlayerPower, choices);
        if (choiceCount == 0)
        {
            this.ActiveAttribute = null;
            return;
        }

        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF popupRect = GetPopupRect(in rightCard, s, choiceCount);

        // Pass 1 (Geometry): dim the underlying sheet so rows/+ buttons never compete visually.
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s_scrimColor);
        UiWindowFrame.DrawDialog(geometryBatch, in popupRect, skin.SoftShadows);
        ulong tn = world.LocalPlayerPotential;
        float mark = MathF.Round(12f * s);
        for (int i = 0; i < choiceCount; i++)
        {
            if (tn < costCurve.ComputeBatchCost(curSteps, choices[i]))
            {
                RectangleF btn = GetChoiceRect(in popupRect, i, s);
                UiGlyphs.DrawLacking(geometryBatch, new RectangleF(btn.X + MathF.Round(6f * s), btn.Y + MathF.Floor((btn.Height - mark) * 0.5f), mark, mark));
            }
        }

        geometryBatch.End();

        // Pass 2 (Skin): the choice buttons (a disabled fill is faint, so the mark under it stays readable).
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        for (int i = 0; i < choiceCount; i++)
        {
            RectangleF btn = GetChoiceRect(in popupRect, i, s);
            bool ok = tn >= costCurve.ComputeBatchCost(curSteps, choices[i]);
            UiButton.Draw(spriteBatch, skin, in btn, UiButtonKind.Primary, UiButton.Resolve(in btn, mouseScreenPos, pointerDown, ok));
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
            UiMetrics.TitleScale);

        for (int i = 0; i < choiceCount; i++)
        {
            ushort steps = choices[i];
            ulong cost = costCurve.ComputeBatchCost(curSteps, steps);
            bool ok = tn >= cost;
            RectangleF btn = GetChoiceRect(in popupRect, i, s);
            string gainStr = _gains[i].Get(
                (popupAttr, cfg, steps, GameText.Current.Version),
                static k => FormatStepGain(k.Attr, k.Config, k.Steps));
            string costText = _labels[i].Get(
                (popupAttr, steps, cost, ok, GameText.Current.Version),
                static k => GameText.Format("character.tn_cost", new TextArg("tn", PowerNumberFormatter.FormatCompact(k.Cost))));
            ColorRgba color = ok ? UiPalette.TextPrimary : UiPalette.TextDisabled;

            // The gain and the price have a line each, so neither is cut to make room for the other.
            for (int line = 0; line < 2; line++)
            {
                RectangleF at = GetChoiceLineRect(in btn, line);
                NineSliceUiSkin.DrawCenteredTruncatedText(
                    spriteBatch, uiFont, line == 0 ? gainStr : costText, in at, ChoiceTextWidth(in btn, s), color, black, ChoiceTextScale);
            }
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

    /// <summary>Width of a choice button's words, clear of the mark that says it cannot be paid.</summary>
    internal static float ChoiceTextWidth(in RectangleF button, float s) => button.Width - MathF.Round(40f * s);

    /// <summary>Gets line <paramref name="line"/> of a choice button: the gain, then its price.</summary>
    internal static RectangleF GetChoiceLineRect(in RectangleF button, int line) =>
        new(button.X, button.Y + (line * button.Height * 0.5f), button.Width, button.Height * 0.5f);

    internal static string FormatStepGain(PrimaryAttributeId attr, ProgressionConfig cfg, ushort steps)
    {
        Carbon.Progression.Characters.StatBlock? eff = cfg.Attributes.Get(attr);
        return eff is null ? $"+{steps}" : CharacterStatsPreview.Describe(eff, steps);
    }
}
