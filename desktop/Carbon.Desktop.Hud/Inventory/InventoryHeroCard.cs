// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Progression.Characters;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>The card beside the figure: the hero's name and power, the money and four combat stats.</summary>
internal sealed class InventoryHeroCard
{
    private const float NameRow = 16f;
    private const float MoneyRow = 38f;
    private const float RuleTop = 52f;
    private const float RowsTop = 57f;

    private readonly CharacterStatsPreview _stats = new();
    private readonly CachedLabel<(ulong Power, int Version)> _power = new();
    private readonly CachedText _health = new();
    private readonly CachedLabel<(int Attack, int Version)> _attack = new();
    private readonly CachedLabel<(int Defense, int Version)> _defense = new();
    private readonly CachedLabel<(float Crit, int Version)> _crit = new();

    /// <summary>Draws the card, the coin and the diamond in a skin pass.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(world);
        _ = _stats.Update(world, world, world.Progression?.Current, hovered: null);
        UiSurface.DrawCard(spriteBatch, skin, in card);
        float left = card.X + UiMetrics.CardInset;
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(left, card.Y + MoneyRow), diamond: false);
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(DiamondLeft(in card), card.Y + MoneyRow), diamond: true);
        skin.DrawEdge(spriteBatch, new RectangleF(left, card.Y + RuleTop, card.Width - (UiMetrics.CardInset * 2f), 1f), UiSide.Top, 1f, UiPalette.Hairline);
    }

    /// <summary>
    /// Draws the name and the stats' names in a text pass. Words and numbers are two calls because each font is its own
    /// texture, and going back and forth would cost a draw per line.
    /// </summary>
    public void DrawWords(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world, in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        const float scale = UiMetrics.BodyScale;
        float left = card.X + UiMetrics.CardInset;
        float powerWidth = fonts.Numeric.MeasureString(this.Power(world), scale: scale).Width;
        string hero = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        float room = card.Width - (UiMetrics.CardInset * 2f) - powerWidth - 8f;
        Text(spriteBatch, fonts.Ui, NineSliceUiSkin.TruncateToWidth(fonts.Ui, hero, room, 1f), left, card.Y + NameRow, UiPalette.TextWarm, 1f);

        if (_stats.Config is null)
        {
            Text(spriteBatch, fonts.Ui, GameText.Get("character.syncing"), left, card.Y + RowsTop + (InventoryModalLayout.CardRowHeight * 0.5f), UiPalette.TextMuted, scale);
            return;
        }

        DrawName(spriteBatch, fonts, "tooltip.stat.health", in card, 0);
        DrawName(spriteBatch, fonts, "inventory.row.attack", in card, 1);
        DrawName(spriteBatch, fonts, "tooltip.stat.defense", in card, 2);
        DrawName(spriteBatch, fonts, "tooltip.stat.crit", in card, 3);
    }

    /// <summary>Draws the power, the two balances and the stats' values in a text pass.</summary>
    public void DrawNumbers(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        const float scale = UiMetrics.BodyScale;
        float left = card.X + UiMetrics.CardInset;
        string power = this.Power(world);
        float powerWidth = fonts.Numeric.MeasureString(power, scale: scale).Width;
        Text(spriteBatch, fonts.Numeric, power, card.Right - UiMetrics.CardInset - powerWidth, card.Y + NameRow, UiPalette.TextPrimary, scale);
        MoneyText.DrawText(spriteBatch, skin, fonts.Numeric, world.LocalPlayerGold, new Vector2(left, card.Y + MoneyRow), diamond: false);
        MoneyText.DrawText(spriteBatch, skin, fonts.Numeric, world.LocalPlayerDiamonds, new Vector2(DiamondLeft(in card), card.Y + MoneyRow), diamond: true);
        if (_stats.Config is null)
        {
            return;
        }

        DerivedCharacterStats now = _stats.Current;
        string health = _health.Format(
            "inventory.value.health",
            new TextArg("hp", (long)MathF.Ceiling(world.LocalPlayerHealth)),
            new TextArg("max_hp", (long)MathF.Ceiling(world.LocalPlayerMaxHealth)));
        string attack = _attack.Get(((int)MathF.Round(now.AttackMultiplier * 100f), GameText.Current.Version), static k =>
            string.Create(CultureInfo.InvariantCulture, $"{k.Attack}%"));
        string defense = _defense.Get(((int)MathF.Round(now.Defense), GameText.Current.Version), static k => k.Defense.ToString(CultureInfo.InvariantCulture));
        string crit = _crit.Get((now.CritChance, GameText.Current.Version), static k =>
            string.Create(CultureInfo.InvariantCulture, $"{k.Crit * 100f:0.#}%"));

        DrawValue(spriteBatch, fonts, health, in card, 0);
        DrawValue(spriteBatch, fonts, attack, in card, 1);
        DrawValue(spriteBatch, fonts, defense, in card, 2);
        DrawValue(spriteBatch, fonts, crit, in card, 3);
    }

    private string Power(IWorldReadModel world) => _power.Get((world.LocalPlayerPower, GameText.Current.Version), static k =>
        GameText.Format("hud.power_short", new TextArg("power", PowerNumberFormatter.FormatExact(k.Power))));

    private static float DiamondLeft(in RectangleF card) => card.X + MathF.Floor(card.Width * 0.5f);

    private static float RowMiddle(in RectangleF card, int row) => card.Y + RowsTop + (InventoryModalLayout.CardRowHeight * (row + 0.5f));

    private static void DrawName(SpriteBatch spriteBatch, GameFontSet fonts, string key, in RectangleF card, int row) =>
        Text(spriteBatch, fonts.Ui, GameText.Get(key), card.X + UiMetrics.CardInset, RowMiddle(in card, row), UiPalette.TextMuted, UiMetrics.BodyScale);

    private static void DrawValue(SpriteBatch spriteBatch, GameFontSet fonts, string value, in RectangleF card, int row)
    {
        float width = fonts.Numeric.MeasureString(value, scale: UiMetrics.BodyScale).Width;
        Text(spriteBatch, fonts.Numeric, value, card.Right - UiMetrics.CardInset - width, RowMiddle(in card, row), UiPalette.TextPrimary, UiMetrics.BodyScale);
    }

    private static void Text(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float middle, ColorRgba color, float scale) =>
        spriteBatch.DrawOutlinedString(
            font, text, new Vector2(MathF.Floor(x), MathF.Floor(middle - (font.LineHeight * scale * 0.5f))), color, UiPalette.TextOutline, 1, scale);
}
