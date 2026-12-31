// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The head of the attributes: their caption, the Potential as one number beside its sign, and, when it pays for none of
/// the open prices, one line of where it comes from.
/// </summary>
internal sealed class PotentialHeader
{
    private readonly CachedLabel<(ulong Potential, int Version)> _potential = new();

    /// <summary>Gets whether something is open to buy and the Potential pays for none of it.</summary>
    public static bool PaysForNothing(IWorldCombatView combat)
    {
        bool open = false;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            AttributeOffer offer = AttributeOffer.For(combat, CharacterStatsPreview.Attributes[i]);
            if (offer.CanBuy)
            {
                return false;
            }

            open |= offer.Open;
        }

        return open;
    }

    /// <summary>Gets whether some open price is one the Potential pays.</summary>
    public static bool PaysForSomething(IWorldCombatView combat)
    {
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            if (AttributeOffer.For(combat, CharacterStatsPreview.Attributes[i]).CanBuy)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the sign and the number of the Potential, the part a tip hangs on.</summary>
    public RectangleF Number(BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout)
    {
        RectangleF header = layout.AttributesHeader;
        float width = font.MeasureString(this.Text(combat), scale: UiMetrics.TitleScale).Width + 16f;
        return new RectangleF(header.Right - width, header.Y, width, header.Height);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout)
    {
        RectangleF number = this.Number(font, combat, in layout);
        UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Potential, new Vector2(number.X + 5f, number.Y + (number.Height * 0.5f)), UiPalette.SuccessText);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout, bool showHint = true)
    {
        RectangleF header = layout.AttributesHeader;
        float start = SheetText.DrawRight(spriteBatch, font, this.Text(combat), header.Right, header.Y, UiPalette.SuccessText, UiMetrics.TitleScale);
        SheetText.Draw(spriteBatch, font, GameText.Get("character.attributes"), header.X, header.Y, start - header.X - 24f, UiPalette.TextWarm, UiMetrics.TitleScale);
        if (showHint && PaysForNothing(combat))
        {
            RectangleF hint = layout.Hint;
            SheetText.Draw(spriteBatch, font, GameText.Get("character.potential_hint"), hint.X, hint.Y, hint.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }
    }

    private string Text(IWorldCombatView combat) => _potential.Get(
        (combat.LocalPlayerPotential, GameText.Current.Version),
        static k => GameText.Numbers.Quantity(k.Potential));
}
