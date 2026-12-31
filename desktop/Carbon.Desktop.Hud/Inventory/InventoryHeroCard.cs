// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The card beside the figure: the hero's name, Power and Potential, the money and six values of the sheet, in the words and
/// with the writers and tips of the sheet (<see cref="SheetValues"/>).
/// </summary>
internal sealed class InventoryHeroCard
{
    // The rows, by the words of the sheet's values.
    private static readonly int[] s_rows =
    [
        IndexOf("stat.max_hp"), IndexOf("stat.atk"), IndexOf("stat.def"),
        IndexOf("stat.mres"), IndexOf("stat.crit"), IndexOf("stat.evasion"),
    ];

    private readonly CharacterStatsPreview _stats = new();
    private readonly SheetValueTexts _values = new();
    private readonly FittedAmount _power = new("hud.power_short", "power");
    private readonly FittedAmount _potential = new("hud.potential_short", "tn");
    private readonly CachedLabel<(int Row, object Config, SheetReading Reading, int Version)> _tip = new();

    /// <summary>Takes this frame's numbers; call it once before the passes.</summary>
    public void Refresh(ICharacterProfile profile, IWorldCombatView combat, IWorldInventoryView inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(inventory);
        if (_stats.Update(profile, combat, inventory, combat.Progression?.Current, hovered: null))
        {
            _values.Refresh(_stats);
        }
    }

    /// <summary>Gets the row <paramref name="mouse"/> rests on, or -1.</summary>
    public static int RowAt(in RectangleF card, Vector2? mouse)
    {
        if (mouse is not { } at)
        {
            return -1;
        }

        for (int row = 0; row < InventoryModalLayout.CardRows; row++)
        {
            if (InventoryModalLayout.GetCardRowRect(in card, row).Contains(at))
            {
                return row;
            }
        }

        return -1;
    }

    /// <summary>Gets the tip of row <paramref name="row"/>; empty before the rules are synced.</summary>
    public string Tip(int row)
    {
        if (_stats.Config is not { } config || (uint)row >= InventoryModalLayout.CardRows)
        {
            return string.Empty;
        }

        SheetReading reading = new(_stats.Current, config, _stats.Level);
        return _tip.Get(
            (s_rows[row], config, reading, GameText.Current.Version), static k => SheetValues.All[k.Row].Tip(k.Reading));
    }

    /// <summary>Draws the card, the coin and the diamond in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF card)
    {
        UiSurface.DrawCard(spriteBatch, skin, in card);
        float left = card.X + UiMetrics.CardInset;
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(left, card.Y + InventoryModalLayout.CardMoney), diamond: false);
        MoneyText.DrawSign(spriteBatch, skin, new Vector2(DiamondLeft(in card), card.Y + InventoryModalLayout.CardMoney), diamond: true);
        skin.DrawEdge(
            spriteBatch, new RectangleF(left, card.Y + InventoryModalLayout.CardRule, card.Width - (UiMetrics.CardInset * 2f), 1f), UiSide.Top, 1f, UiPalette.Hairline);
    }

    /// <summary>
    /// Draws the name and the rows' words in a text pass. Words and numbers are two calls because each font is its own
    /// texture, and going back and forth would cost a draw per line.
    /// </summary>
    public void DrawWords(SpriteBatch spriteBatch, GameFontSet fonts, ICharacterProfile profile, in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(profile);
        float left = card.X + UiMetrics.CardInset;
        string hero = string.IsNullOrWhiteSpace(profile.ActiveCharacterName) ? GameText.Get("character.hero") : profile.ActiveCharacterName;
        float room = card.Width - (UiMetrics.CardInset * 2f);
        Text(spriteBatch, fonts.Ui, UiText.TruncateToWidth(fonts.Ui, hero, room, 1f), left, card.Y + InventoryModalLayout.CardName, UiPalette.TextWarm, 1f);

        if (_stats.Config is null)
        {
            Text(spriteBatch, fonts.Ui, GameText.Get("character.syncing"), left, Middle(in card, 0), UiPalette.TextMuted, UiMetrics.CaptionScale);
            return;
        }

        for (int row = 0; row < InventoryModalLayout.CardRows; row++)
        {
            Text(spriteBatch, fonts.Ui, GameText.Get(SheetValues.All[s_rows[row]].LabelKey), left, Middle(in card, row), UiPalette.TextMuted, UiMetrics.CaptionScale);
        }
    }

    /// <summary>Draws the Power, the Potential, the two balances and the rows' values in a text pass.</summary>
    public void DrawNumbers(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldCombatView combat, IWorldEconomyView economy,
        in RectangleF card)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(economy);
        const float scale = UiMetrics.BodyScale;
        float left = card.X + UiMetrics.CardInset;
        float room = card.Width - (UiMetrics.CardInset * 2f);
        BitmapFont font = fonts.Numeric;
        Text(spriteBatch, font, _power.Get(combat.LocalPlayerPower, room, font, scale), left, card.Y + InventoryModalLayout.CardPower,
            UiPalette.TextPrimary, scale);
        ColorRgba potential = PotentialHeader.PaysForSomething(combat) ? UiPalette.SuccessText : UiPalette.TextPrimary;
        Text(spriteBatch, font, _potential.Get(combat.LocalPlayerPotential, room, font, scale), left, card.Y + InventoryModalLayout.CardPotential,
            potential, scale);
        MoneyText.DrawText(spriteBatch, skin, font, economy.LocalPlayerGold, new Vector2(left, card.Y + InventoryModalLayout.CardMoney),
            diamond: false);
        MoneyText.DrawText(spriteBatch, skin, font, economy.LocalPlayerDiamonds,
            new Vector2(DiamondLeft(in card), card.Y + InventoryModalLayout.CardMoney), diamond: true);
        if (_stats.Config is null)
        {
            return;
        }

        for (int row = 0; row < InventoryModalLayout.CardRows; row++)
        {
            string value = _values.Get(s_rows[row], out _);
            float width = font.MeasureString(value, scale: UiMetrics.CaptionScale).Width;
            Text(spriteBatch, font, value, card.Right - UiMetrics.CardInset - width, Middle(in card, row), UiPalette.TextPrimary, UiMetrics.CaptionScale);
        }
    }

    private static float Middle(in RectangleF card, int row)
    {
        RectangleF line = InventoryModalLayout.GetCardRowRect(in card, row);
        return line.Y + (line.Height * 0.5f);
    }

    private static int IndexOf(string labelKey)
    {
        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            if (SheetValues.All[i].LabelKey == labelKey)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"The sheet has no value '{labelKey}'.");
    }

    private static float DiamondLeft(in RectangleF card) => card.X + MathF.Floor(card.Width * 0.5f);

    private static void Text(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float middle, ColorRgba color, float scale) =>
        spriteBatch.DrawOutlinedString(
            font, text, new Vector2(MathF.Floor(x), MathF.Floor(middle - (font.LineHeight * scale * 0.5f))), color, UiPalette.TextOutline, scale);
}
