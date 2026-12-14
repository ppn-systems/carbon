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
    private static readonly ushort[] s_choices = [1, 10, 100];
    private static readonly ColorRgba s_scrimColor = new(6, 8, 14, 178);

    private readonly CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>[] _labels =
        CachedLabel<(PrimaryAttributeId Attr, uint Steps, ulong Cost, bool Affordable, int Version)>.Rows(s_choices.Length);

    public PrimaryAttributeId? ActiveAttribute { get; private set; }

    public void Open(PrimaryAttributeId attribute) => this.ActiveAttribute = attribute;

    public void Close() => this.ActiveAttribute = null;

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

        RectangleF popupRect = GetPopupRect(in rightCard, layout.Scale);
        if (!popupRect.Contains(mousePos))
        {
            this.ActiveAttribute = null;
            return true;
        }

        ProgressionConfig? cfg = world.Progression?.Current;
        uint curSteps = world.GetAttributePoints(attr);
        for (int i = 0; i < s_choices.Length; i++)
        {
            if (GetChoiceRect(in popupRect, i, layout.Scale).Contains(mousePos))
            {
                ushort steps = s_choices[i];
                ulong cost = cfg?.AttributeCost.ComputeBatchCost(curSteps, steps) ?? 0UL;
                if (cfg is not null && world.LocalPlayerPotential >= cost)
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

        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF popupRect = GetPopupRect(in rightCard, s);

        // Pass 1 (Geometry): dim the underlying sheet so rows/+ buttons never compete visually.
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s_scrimColor);
        geometryBatch.End();

        // Pass 2 (Skin): opaque popup frame + 3 choice buttons.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, in popupRect, UiPalette.BorderActive, bodyAlpha: 255);
        uint curSteps = world.GetAttributePoints(popupAttr);
        ulong tn = world.LocalPlayerPotential;
        for (int i = 0; i < s_choices.Length; i++)
        {
            RectangleF btn = GetChoiceRect(in popupRect, i, s);
            ulong cost = cfg.AttributeCost.ComputeBatchCost(curSteps, s_choices[i]);
            bool ok = tn >= cost;
            bool hov = ok && mouseScreenPos.HasValue && btn.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in btn,
                ok ? (hov ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
                ok ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        spriteBatch.End();

        // Pass 3 (Text): attribute header + 3 choice labels.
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

        for (int i = 0; i < s_choices.Length; i++)
        {
            ushort steps = s_choices[i];
            ulong cost = cfg.AttributeCost.ComputeBatchCost(curSteps, steps);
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

    internal static RectangleF GetPopupRect(in RectangleF rightCard, float s)
    {
        float w = MathF.Round(268f * s);
        float h = MathF.Round(180f * s);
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
        if (eff is null)
        {
            return $"+{steps}";
        }

        return attr switch
        {
            PrimaryAttributeId.MaxHealth => $"+{PowerNumberFormatter.FormatExact((ulong)MathF.Round(eff.MaxHealth * steps))} {GameText.Get("stat.unit_hp")}",
            PrimaryAttributeId.MaxMana => $"+{PowerNumberFormatter.FormatExact((ulong)MathF.Round(eff.MaxMana * steps))} {GameText.Get("stat.unit_mp")}",
            PrimaryAttributeId.Attack => $"+{MathF.Round(eff.Attack * 100f * steps):0.#}%",
            PrimaryAttributeId.SpellPower => $"+{MathF.Round(eff.SpellPower * 100f * steps):0.#}%",
            PrimaryAttributeId.Defense => $"+{MathF.Round(eff.Defense * steps):0.#}",
            PrimaryAttributeId.MagicResist => $"+{MathF.Round(eff.MagicResist * steps):0.#}",
            _ => $"+{steps}",
        };
    }
}
