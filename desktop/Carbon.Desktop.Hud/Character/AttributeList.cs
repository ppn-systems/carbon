// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The right card of the character sheet: the Potential to spend and one row for each attribute with its points, what one
/// point gives, its price and a plus button. Only a price that cannot be paid is red.
/// </summary>
internal sealed class AttributeList
{
    private static readonly int s_count = CharacterStatsPreview.Attributes.Length;

    private readonly CachedLabel<(ulong Potential, int Version)> _potential = new();
    private readonly CachedLabel<(string Name, uint Points, uint MaxSteps, bool Previewing, int Version)>[] _names = CachedLabel<(string Name, uint Points, uint MaxSteps, bool Previewing, int Version)>.Rows(s_count);
    private readonly CachedLabel<(ulong Cost, int Version)>[] _costs = CachedLabel<(ulong Cost, int Version)>.Rows(s_count);
    private readonly CachedLabel<(string RealmCode, ulong MinPower, int Version)>[] _locks = CachedLabel<(string RealmCode, ulong MinPower, int Version)>.Rows(s_count);

    /// <summary>Width the two lines of a row have, from the row's left padding to its plus button.</summary>
    public static float LineWidth(in CharacterSheetLayout layout) =>
        layout.Plus(0).X - layout.AttributeRow(0).X - MathF.Round(16f * layout.Window.Scale);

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

    /// <summary>Draws the card, rows and buttons; returns the attribute a point of which is being considered.</summary>
    public static PrimaryAttributeId? DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in CharacterSheetLayout layout, Vector2? mouse, bool pointerDown)
    {
        RectangleF card = layout.RightCard;
        UiSurface.DrawCard(spriteBatch, skin, in card);
        PrimaryAttributeId? hovered = null;
        for (int row = 0; row < s_count; row++)
        {
            bool canBuy = CanBuy(world, CharacterStatsPreview.Attributes[row]);
            RectangleF box = layout.AttributeRow(row);
            RectangleF plus = layout.Plus(row);
            bool over = canBuy && mouse is { } at && plus.Contains(at);
            hovered = over ? CharacterStatsPreview.Attributes[row] : hovered;
            UiRow.Draw(spriteBatch, skin, in box, over);
            UiButton.Draw(spriteBatch, skin, in plus, UiButtonKind.Primary, UiButton.Resolve(in plus, mouse, pointerDown, canBuy));
        }

        return hovered;
    }

    public static void DrawGeometry(GeometryBatch batch, IWorldReadModel world, in CharacterSheetLayout layout)
    {
        for (int row = 0; row < s_count; row++)
        {
            RectangleF plus = layout.Plus(row);
            UiGlyphs.DrawPlus(batch, in plus, CanBuy(world, CharacterStatsPreview.Attributes[row]) ? UiPalette.TextPrimary : UiPalette.TextDisabled);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world, CharacterStatsPreview preview, in CharacterSheetLayout layout)
    {
        this.DrawHeader(spriteBatch, fonts.Ui, world, in layout);
        ProgressionConfig? cfg = world.Progression?.Current;
        ulong power = world.LocalPlayerPower;
        for (int row = 0; row < s_count; row++)
        {
            PrimaryAttributeId attribute = CharacterStatsPreview.Attributes[row];
            uint steps = world.GetAttributePoints(attribute);
            bool maxed = cfg is not null && cfg.AttributeSteps.GetRemainingSteps(attribute, steps, power) == 0U;
            bool previewing = !maxed && preview.PreviewAttribute == attribute;
            RectangleF box = layout.AttributeRow(row);
            float left = box.X + UiMetrics.Space2;
            float width = LineWidth(in layout);
            float priceWidth = 0f;
            if (!maxed && cfg is not null)
            {
                ulong cost = cfg.AttributeSteps.GetAttributeCost(attribute).ComputeBatchCost(steps, 1);
                string price = _costs[row].Get(
                    (cost, GameText.Current.Version),
                    static k => GameText.Format("character.tn_cost", new TextArg("tn", k.Cost)));
                priceWidth = fonts.Ui.MeasureString(price, scale: UiMetrics.CaptionScale).Width;
                ColorRgba priceColor = world.LocalPlayerPotential >= cost ? UiPalette.TextWarm : UiPalette.DangerText;
                spriteBatch.DrawOutlinedString(fonts.Ui, price, new Vector2(left + width - priceWidth, box.Y + 7f), priceColor, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
            }

            string name = _names[row].Get(
                (CharacterStatsPreview.NameOf(attribute), steps, cfg?.AttributeSteps.GetEffectiveMaxSteps(attribute, power) ?? 0U, previewing, GameText.Current.Version),
                static k => FormatHeader(k.Name, k.Points, k.MaxSteps, k.Previewing));
            ColorRgba nameColor = maxed ? UiPalette.TextWarm : previewing ? UiPalette.SuccessText : UiPalette.TextPrimary;
            Draw(spriteBatch, fonts.Ui, name, new Vector2(left, box.Y + 5f), width - priceWidth - UiMetrics.Space1, nameColor, UiMetrics.BodyScale);

            Vector2 second = new(left, box.Y + 24f);
            if (maxed)
            {
                (string reason, ColorRgba color) = this.Reason(row, cfg!, attribute, steps, power);
                Draw(spriteBatch, fonts.Ui, reason, second, width, color, UiMetrics.CaptionScale);
            }
            else
            {
                Draw(spriteBatch, fonts.Ui, preview.DescribePerPoint(attribute), second, width, UiPalette.TextMuted, UiMetrics.CaptionScale);
            }
        }
    }

    private static bool CanBuy(IWorldReadModel world, PrimaryAttributeId attribute)
    {
        if (world.Progression?.Current is not { } cfg)
        {
            return false;
        }

        uint steps = world.GetAttributePoints(attribute);
        return cfg.AttributeSteps.GetRemainingSteps(attribute, steps, world.LocalPlayerPower) > 0U &&
            world.LocalPlayerPotential >= cfg.AttributeSteps.GetAttributeCost(attribute).ComputeBatchCost(steps, 1);
    }

    private static string FormatHeader(string name, uint points, uint maxSteps, bool previewing)
    {
        NumberText numbers = GameText.Numbers;
        string at = numbers.Quantity(points);
        string next = numbers.Quantity(points + 1U);
        string max = numbers.Quantity(maxSteps);
        if (maxSteps == 0U)
        {
            return previewing ? $"{name}  {at} > {next}" : $"{name}  {at}";
        }

        return previewing ? $"{name}  {at}/{max} > {next}/{max}" : $"{name}  {at}/{max}";
    }

    private (string Text, ColorRgba Color) Reason(int row, ProgressionConfig cfg, PrimaryAttributeId attribute, uint steps, ulong power)
    {
        if (cfg.AttributeSteps.ResolveRequiredRealmForMoreSteps(attribute, steps, power) is not { } realm)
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

    private void DrawHeader(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in CharacterSheetLayout layout)
    {
        RectangleF header = layout.AttributesHeader;
        string potential = _potential.Get(
            (world.LocalPlayerPotential, GameText.Current.Version),
            static k => GameText.Format("character.potential_exact", new TextArg("tn", k.Potential)));
        float width = font.MeasureString(potential, scale: UiMetrics.BodyScale).Width;
        Draw(spriteBatch, font, GameText.Get("character.attributes"), new Vector2(header.X, header.Y), header.Width - width - UiMetrics.Space2, UiPalette.TextWarm, UiMetrics.TitleScale);
        Draw(spriteBatch, font, potential, new Vector2(header.Right - width, header.Y + 1f), width + 1f, UiPalette.SuccessText, UiMetrics.BodyScale);
    }

    private static void Draw(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 at, float width, ColorRgba color, float scale) =>
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, text, at, width, color, UiPalette.TextOutline, scale);
}
