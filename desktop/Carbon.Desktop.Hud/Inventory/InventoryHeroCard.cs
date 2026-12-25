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
    private const float StatsTop = 57f;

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

    /// <summary>Draws the name, the power, the two balances and the stat rows in a text pass.</summary>
    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        const float scale = UiMetrics.BodyScale;
        float left = card.X + UiMetrics.CardInset;
        float right = card.Right - UiMetrics.CardInset;

        string power = _power.Get((world.LocalPlayerPower, GameText.Current.Version), static k =>
            GameText.Format("hud.power_short", new TextArg("power", PowerNumberFormatter.FormatExact(k.Power))));
        float powerWidth = fonts.Numeric.MeasureString(power, scale: scale).Width;
        string hero = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        Text(spriteBatch, fonts.Ui, NineSliceUiSkin.TruncateToWidth(fonts.Ui, hero, right - left - powerWidth - 8f, 1f), left, card.Y + NameRow, UiPalette.TextWarm, 1f);
        Text(spriteBatch, fonts.Numeric, power, right - powerWidth, card.Y + NameRow, UiPalette.TextPrimary, scale);

        MoneyText.DrawText(spriteBatch, skin, fonts.Numeric, world.LocalPlayerGold, new Vector2(left, card.Y + MoneyRow), diamond: false);
        MoneyText.DrawText(spriteBatch, skin, fonts.Numeric, world.LocalPlayerDiamonds, new Vector2(DiamondLeft(in card), card.Y + MoneyRow), diamond: true);

        if (_stats.Config is null)
        {
            Text(spriteBatch, fonts.Ui, GameText.Get("character.syncing"), left, card.Y + StatsTop + (InventoryModalLayout.StatRowHeight * 0.5f), UiPalette.TextMuted, scale);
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

        DrawRow(spriteBatch, fonts, "tooltip.stat.health", health, in card, 0);
        DrawRow(spriteBatch, fonts, "inventory.row.attack", attack, in card, 1);
        DrawRow(spriteBatch, fonts, "tooltip.stat.defense", defense, in card, 2);
        DrawRow(spriteBatch, fonts, "tooltip.stat.crit", crit, in card, 3);
    }

    private static float DiamondLeft(in RectangleF card) => card.X + MathF.Floor(card.Width * 0.5f);

    private static void DrawRow(SpriteBatch spriteBatch, GameFontSet fonts, string labelKey, string value, in RectangleF card, int row)
    {
        const float scale = UiMetrics.BodyScale;
        float middle = card.Y + StatsTop + (InventoryModalLayout.StatRowHeight * (row + 0.5f));
        Text(spriteBatch, fonts.Ui, GameText.Get(labelKey), card.X + UiMetrics.CardInset, middle, UiPalette.TextMuted, scale);
        float width = fonts.Numeric.MeasureString(value, scale: scale).Width;
        Text(spriteBatch, fonts.Numeric, value, card.Right - UiMetrics.CardInset - width, middle, UiPalette.TextPrimary, scale);
    }

    private static void Text(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float middle, ColorRgba color, float scale) =>
        spriteBatch.DrawOutlinedString(
            font, text, new Vector2(MathF.Floor(x), MathF.Floor(middle - (font.LineHeight * scale * 0.5f))), color, UiPalette.TextOutline, 1, scale);
}
