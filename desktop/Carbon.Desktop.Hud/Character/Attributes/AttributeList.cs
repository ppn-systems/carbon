// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// One row for each attribute: its points, what a point gives, a gauge of how far this realm lets it go, the price and a
/// plus. A price that cannot be paid is muted and carries a cross.
/// </summary>
internal sealed class AttributeList
{
    private const float RightInset = 6f;
    private const float SignRoom = 11f;
    private const float CrossSide = 8f;

    private static readonly int s_count = CharacterStatsPreview.Attributes.Length;

    private readonly CachedLabel<(PrimaryAttributeId Attribute, uint Points, uint Max, bool Previewing, int Version)>[] _names =
        CachedLabel<(PrimaryAttributeId Attribute, uint Points, uint Max, bool Previewing, int Version)>.Rows(s_count);

    private readonly CachedLabel<(ulong Cost, int Version)>[] _prices = CachedLabel<(ulong Cost, int Version)>.Rows(s_count);
    private readonly CachedLabel<(StatBlock Block, int Version)>[] _gains = CachedLabel<(StatBlock Block, int Version)>.Rows(s_count);
    private readonly CachedLabel<(string RealmCode, ulong MinPower, int Version)>[] _locks = CachedLabel<(string RealmCode, ulong MinPower, int Version)>.Rows(s_count);

    /// <summary>Gets the width the two lines of a row have, from the row's left padding to its plus button.</summary>
    public static float LineWidth(in CharacterSheetLayout layout) =>
        layout.Plus(0).X - layout.AttributeRow(0).X - UiMetrics.Space2 - RightInset;

    /// <summary>Gets the attribute whose plus button is at <paramref name="mouse"/>.</summary>
    public static bool TryHitPlus(in CharacterSheetLayout layout, Vector2 mouse, out PrimaryAttributeId attribute)
    {
        for (int row = 0; row < s_count; row++)
        {
            if (layout.Plus(row).Contains(mouse))
            {
                attribute = CharacterStatsPreview.Attributes[row];
                return true;
            }
        }

        attribute = PrimaryAttributeId.MaxHealth;
        return false;
    }

    /// <summary>Gets the attribute a point of which is being considered: the one whose plus is under the pointer and can be paid.</summary>
    public static PrimaryAttributeId? Considered(IWorldCombatView combat, in CharacterSheetLayout layout, Vector2? mouse) =>
        mouse is { } at && TryHitPlus(in layout, at, out PrimaryAttributeId attribute) && AttributeOffer.For(combat, attribute).CanBuy ? attribute : null;

    /// <summary>Draws the rows, gauges, price signs and buttons in a skin pass.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout,
        Vector2? mouse, bool pointerDown)
    {
        for (int row = 0; row < s_count; row++)
        {
            AttributeOffer offer = AttributeOffer.For(combat, CharacterStatsPreview.Attributes[row]);
            RectangleF box = layout.AttributeRow(row);
            RectangleF plus = layout.Plus(row);
            UiRow.Draw(spriteBatch, skin, in box, offer.CanBuy && mouse is { } at && plus.Contains(at));
            UiButton.Draw(spriteBatch, skin, in plus, UiButtonKind.Primary, UiButton.Resolve(in plus, mouse, pointerDown, offer.CanBuy));
            if (offer.Max > 0U)
            {
                RectangleF gauge = new(box.X + UiMetrics.Space2, box.Bottom - 3f, plus.X - box.X - (UiMetrics.Space2 * 2f), 2f);
                UiGauge.Draw(spriteBatch, skin, in gauge, (float)offer.Points / offer.Max, UiPalette.XpFill);
            }

            if (offer.Open)
            {
                Vector2 sign = new(this.PriceLeft(font, row, offer.Cost, in layout) - 7f, box.Y + 10f);
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Potential, sign, offer.Affordable ? UiPalette.TextWarm : UiPalette.TextMuted);
            }
        }
    }

    /// <summary>Draws the plus signs and the crosses of the prices that cannot be paid.</summary>
    public void DrawGeometry(GeometryBatch batch, BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout)
    {
        for (int row = 0; row < s_count; row++)
        {
            AttributeOffer offer = AttributeOffer.For(combat, CharacterStatsPreview.Attributes[row]);
            RectangleF plus = layout.Plus(row);
            UiGlyphs.DrawPlus(batch, in plus, offer.CanBuy ? UiPalette.TextPrimary : UiPalette.TextDisabled);
            if (this.LackingMark(font, combat, row, in layout) is { } cross)
            {
                UiGlyphs.DrawLacking(batch, in cross);
            }
        }
    }

    /// <summary>Gets the cross of row <paramref name="row"/>: an open price the Potential does not pay has one.</summary>
    public RectangleF? LackingMark(BitmapFont font, IWorldCombatView combat, int row, in CharacterSheetLayout layout)
    {
        AttributeOffer offer = AttributeOffer.For(combat, CharacterStatsPreview.Attributes[row]);
        return offer.Open && !offer.Affordable ? this.Cross(font, row, offer.Cost, in layout) : null;
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldCombatView combat, CharacterStatsPreview preview,
        in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ProgressionConfig? config = combat.Progression?.Current;
        for (int row = 0; row < s_count; row++)
        {
            PrimaryAttributeId attribute = CharacterStatsPreview.Attributes[row];
            AttributeOffer offer = AttributeOffer.For(combat, attribute);
            RectangleF box = layout.AttributeRow(row);
            float left = box.X + UiMetrics.Space2;
            float width = LineWidth(in layout);
            bool previewing = offer.Open && preview.PreviewAttribute == attribute;
            float nameRoom = width;
            if (offer.Open)
            {
                string price = this.Price(row, offer.Cost);
                ColorRgba color = offer.Affordable ? UiPalette.TextWarm : UiPalette.TextMuted;
                _ = SheetText.DrawRight(spriteBatch, font, price, layout.Plus(row).X - RightInset, box.Y + 3f, color);
                nameRoom = this.Cross(font, row, offer.Cost, in layout).X - left - UiMetrics.Space1;
            }

            string name = _names[row].Get(
                (attribute, offer.Points, offer.Max, previewing, GameText.Current.Version),
                static k => Header(StatText.NameOf(k.Attribute), k.Points, k.Max, k.Previewing));
            ColorRgba nameColor = !offer.Open && config is not null ? UiPalette.TextWarm : previewing ? UiPalette.SuccessText : UiPalette.TextPrimary;
            SheetText.Draw(spriteBatch, font, name, left, box.Y + 3f, nameRoom, nameColor);
            if (config is null)
            {
                continue;
            }

            if (!offer.Open)
            {
                (string reason, ColorRgba color) = this.Reason(row, config, attribute, offer.Points, combat.LocalPlayerPower);
                SheetText.Draw(spriteBatch, font, reason, left, box.Y + 20f, width, color, UiMetrics.CaptionScale);
            }
            else if (config.Attributes.Get(attribute) is { } block)
            {
                string gain = _gains[row].Get((block, GameText.Current.Version), static k => StatText.Gain(k.Block));
                SheetText.Draw(spriteBatch, font, gain, left, box.Y + 20f, width, UiPalette.TextMuted, UiMetrics.CaptionScale);
            }
        }
    }

    private static string Header(string name, uint points, uint max, bool previewing)
    {
        NumberText numbers = GameText.Numbers;
        string at = numbers.Quantity(points);
        string next = numbers.Quantity(points + 1U);
        if (max == 0U)
        {
            return previewing ? $"{name}  {at} > {next}" : $"{name}  {at}";
        }

        string top = numbers.Quantity(max);
        return previewing ? $"{name}  {at}/{top} > {next}/{top}" : $"{name}  {at}/{top}";
    }

    private string Price(int row, ulong cost) =>
        _prices[row].Get((cost, GameText.Current.Version), static k => GameText.Numbers.Quantity(k.Cost));

    private float PriceLeft(BitmapFont font, int row, ulong cost, in CharacterSheetLayout layout) =>
        MathF.Floor(layout.Plus(row).X - RightInset - font.MeasureString(this.Price(row, cost), scale: UiMetrics.BodyScale).Width);

    private RectangleF Cross(BitmapFont font, int row, ulong cost, in CharacterSheetLayout layout) =>
        new(this.PriceLeft(font, row, cost, in layout) - SignRoom - CrossSide, layout.AttributeRow(row).Y + 6f, CrossSide, CrossSide);

    private (string Text, ColorRgba Color) Reason(int row, ProgressionConfig config, PrimaryAttributeId attribute, uint points, ulong power)
    {
        if (config.AttributeSteps.ResolveRequiredRealmForMoreSteps(attribute, points, power) is not { } realm)
        {
            return (GameText.Get("character.attr_maxed"), UiPalette.TextWarm);
        }

        string text = _locks[row].Get(
            (realm.Code, realm.MinPower, GameText.Current.Version),
            static k => GameText.Format(
                "character.attr_need_realm",
                new TextArg("realm", GameText.PowerRealmName(k.RealmCode)),
                TextArg.Compact("sm", k.MinPower)));
        return (text, PowerRealmPalette.Accent(realm.Tier));
    }
}
