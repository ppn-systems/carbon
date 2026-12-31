// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>Minus, value, plus and an optional Max. Holding a button repeats, Shift steps by ten, wheel up is more.</summary>
internal sealed class UiStepper
{
    public const float Height = 28f;
    public const float RowHeight = 20f;
    public const int ShiftStep = 10;

    private const float MaxWidth = 44f;

    private readonly KeyRepeat _repeat = new();
    private UiStepperPart _held;

    public static RectangleF MinusRect(in RectangleF bounds) => new(bounds.X, bounds.Y, bounds.Height, bounds.Height);

    public static RectangleF PlusRect(in RectangleF bounds, bool hasMax) =>
        new(bounds.Right - bounds.Height - (hasMax ? MaxWidth + UiMetrics.Space1 : 0f), bounds.Y, bounds.Height, bounds.Height);

    public static RectangleF MaxRect(in RectangleF bounds) => new(bounds.Right - MaxWidth, bounds.Y, MaxWidth, bounds.Height);

    public static RectangleF ValueRect(in RectangleF bounds, bool hasMax)
    {
        float left = bounds.X + bounds.Height;
        return new RectangleF(left, bounds.Y, PlusRect(in bounds, hasMax).X - left, bounds.Height);
    }

    public static UiStepperPart HitTest(in RectangleF bounds, bool hasMax, Vector2 point) =>
        MinusRect(in bounds).Contains(point) ? UiStepperPart.Minus
        : PlusRect(in bounds, hasMax).Contains(point) ? UiStepperPart.Plus
        : hasMax && MaxRect(in bounds).Contains(point) ? UiStepperPart.Max
        : UiStepperPart.None;

    /// <summary>
    /// Follows the pointer and gets the change to apply now: the step of a press, then of every repeat while it is held.
    /// Max returns <see cref="int.MaxValue"/>.
    /// </summary>
    public int HandlePointer(in RectangleF bounds, bool hasMax, Vector2 mouse, bool pressed, bool down, bool shift, float dt)
    {
        UiStepperPart under = HitTest(in bounds, hasMax, mouse);
        if (pressed)
        {
            _held = under;
        }
        else if (!down || under != _held)
        {
            _held = UiStepperPart.None;
        }

        bool fires = _repeat.Step(pressed, down && _held != UiStepperPart.None, dt) || pressed;
        if (!fires)
        {
            return 0;
        }

        int step = shift ? ShiftStep : 1;
        return _held switch
        {
            UiStepperPart.Minus => -step,
            UiStepperPart.Plus => step,
            UiStepperPart.Max => int.MaxValue,
            UiStepperPart.None or _ => 0,
        };
    }

    /// <summary>Gets whether the minus button can be pressed.</summary>
    public static bool CanLower(int value, int minimum) => value > minimum;

    /// <summary>Gets whether the plus and Max buttons can be pressed.</summary>
    public static bool CanRaise(int value, int maximum) => value < maximum;

    /// <summary>Draws the buttons in a skin pass; a button at its limit is disabled.</summary>
    public static void Draw(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF bounds,
        int value,
        int minimum,
        int maximum,
        bool hasMax,
        Vector2? mouse,
        bool pointerDown,
        float alpha = 1f)
    {
        DrawButton(spriteBatch, skin, MinusRect(in bounds), UiPixelGlyph.Minus, CanLower(value, minimum), mouse, pointerDown, alpha);
        DrawButton(spriteBatch, skin, PlusRect(in bounds, hasMax), UiPixelGlyph.Plus, CanRaise(value, maximum), mouse, pointerDown, alpha);
        if (hasMax)
        {
            RectangleF max = MaxRect(in bounds);
            UiButtonState state = UiButton.Resolve(in max, mouse, pointerDown, CanRaise(value, maximum));
            UiButton.Draw(spriteBatch, skin, in max, UiButtonKind.Secondary, state);
        }
    }

    /// <summary>Draws the value, and "Max" when there is one, in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF bounds, ReadOnlySpan<char> value, ReadOnlySpan<char> maxLabel, float alpha = 1f)
    {
        bool hasMax = !maxLabel.IsEmpty;
        RectangleF at = ValueRect(in bounds, hasMax);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, value, in at, at.Width, UiPalette.TextPrimary.WithAlphaFactor(alpha), UiPalette.TextOutline.WithAlphaFactor(alpha), UiMetrics.BodyScale);
        if (hasMax)
        {
            RectangleF max = MaxRect(in bounds);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, maxLabel, in max, max.Width, UiPalette.TextPrimary.WithAlphaFactor(alpha), UiPalette.TextOutline.WithAlphaFactor(alpha), UiMetrics.CaptionScale);
        }
    }

    private static void DrawButton(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        RectangleF rect,
        UiPixelGlyph glyph,
        bool enabled,
        Vector2? mouse,
        bool pointerDown,
        float alpha)
    {
        UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown, enabled);
        UiButton.DrawFace(spriteBatch, skin, in rect, UiButton.Fill(UiButtonKind.Secondary, state).WithAlphaFactor(alpha), 0f, enabled ? alpha : 0f);
        UiPixelGlyphs.Draw(spriteBatch, skin, glyph, new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)), UiButton.TextColor(state).WithAlphaFactor(alpha));
    }
}
