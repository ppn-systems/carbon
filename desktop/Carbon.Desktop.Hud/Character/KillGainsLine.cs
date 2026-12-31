// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Rewards;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The line under the attributes' head that says what the worn gems add to a kill's power, potential and gold (ADR-198).
/// Only the gains there are get a word; the text is written again only when a number or the language changes.
/// </summary>
internal sealed class KillGainsLine
{
    private readonly CachedLabel<(float Power, float Potential, float Gold, int Version)> _text = new();

    /// <summary>Gets the line, empty when the gear adds nothing.</summary>
    public string Text(in KillGains gains) => _text.Get(
        (gains.PowerPercent, gains.PotentialPercent, gains.GoldPercent, GameText.Current.Version),
        static k => Write(k.Power, k.Potential, k.Gold));

    /// <summary>Gets the scale the line is read whole at: the caption's, or less for three large gains in long words.</summary>
    public static float ScaleFor(BitmapFont font, string text, float width)
    {
        float wide = font.MeasureString(text, scale: UiMetrics.CaptionScale).Width;
        return wide <= width ? UiMetrics.CaptionScale : UiMetrics.CaptionScale * width / wide;
    }

    /// <summary>Draws the line in <paramref name="box"/> when there is a gain; returns whether it did.</summary>
    public bool Draw(SpriteBatch spriteBatch, BitmapFont font, in KillGains gains, in RectangleF box)
    {
        if (gains.IsEmpty)
        {
            return false;
        }

        string text = this.Text(in gains);
        SheetText.Draw(spriteBatch, font, text, box.X, box.Y, box.Width + 1f, UiPalette.SuccessText, ScaleFor(font, text, box.Width));
        return true;
    }

    private static string Write(float power, float potential, float gold)
    {
        string parts = string.Empty;
        parts = Join(parts, "character.gain_power", power);
        parts = Join(parts, "character.gain_potential", potential);
        parts = Join(parts, "character.gain_gold", gold);
        return parts.Length == 0 ? parts : GameText.Format("character.gains", new TextArg("gains", parts));
    }

    private static string Join(string parts, string key, float percent)
    {
        if (percent <= 0f)
        {
            return parts;
        }

        string part = GameText.Format(key, new TextArg("value", percent, decimals: 1));
        return parts.Length == 0 ? part : $"{parts}, {part}";
    }
}
