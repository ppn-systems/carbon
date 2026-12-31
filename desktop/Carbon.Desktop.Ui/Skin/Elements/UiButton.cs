// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>
/// The button of in-world windows and dialogs (docs/art/hud-ui.md). The rectangle drawn is the rectangle the window
/// hit-tests.
/// </summary>
public static class UiButton
{
    private const float LightHeight = 2f;
    private const float LipHeight = 3f;
    private const float PressShift = 2f;

    /// <summary>Resolves the state of the button at <paramref name="bounds"/>.</summary>
    public static UiButtonState Resolve(in RectangleF bounds, Vector2? mouse, bool pointerDown, bool enabled = true) =>
        !enabled ? UiButtonState.Disabled
        : mouse is not { } point || !bounds.Contains(point) ? UiButtonState.Normal
        : pointerDown ? UiButtonState.Pressed
        : UiButtonState.Hover;

    /// <summary>Gets the flat fill of a button.</summary>
    public static ColorRgba Fill(UiButtonKind kind, UiButtonState state) => state switch
    {
        UiButtonState.Disabled => UiPalette.ButtonDisabledFill,
        UiButtonState.Hover => kind switch
        {
            UiButtonKind.Primary => UiPalette.PrimaryHoverFill,
            UiButtonKind.Danger => UiPalette.DangerHoverFill,
            UiButtonKind.Secondary or _ => UiPalette.ButtonHoverFill,
        },
        UiButtonState.Pressed => kind switch
        {
            UiButtonKind.Primary => UiPalette.PrimaryPressedFill,
            UiButtonKind.Danger => UiPalette.DangerPressedFill,
            UiButtonKind.Secondary or _ => UiPalette.ButtonPressedFill,
        },
        UiButtonState.Normal or _ => kind switch
        {
            UiButtonKind.Primary => UiPalette.PrimaryFill,
            UiButtonKind.Danger => UiPalette.DangerFill,
            UiButtonKind.Secondary or _ => UiPalette.ButtonFill,
        },
    };

    /// <summary>Gets the label colour of a button.</summary>
    public static ColorRgba TextColor(UiButtonState state) =>
        state == UiButtonState.Disabled ? UiPalette.TextDisabled : UiPalette.TextPrimary;

    /// <summary>Gets where the label of a button goes: it moves down with the face while held.</summary>
    public static RectangleF LabelRect(in RectangleF bounds, UiButtonState state) =>
        state == UiButtonState.Pressed ? new RectangleF(bounds.X, bounds.Y + PressShift, bounds.Width, bounds.Height) : bounds;

    /// <summary>Draws the label centred on the button and cut to its width, in a window's text pass.</summary>
    public static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> label, in RectangleF bounds, UiButtonState state, float scale = UiMetrics.BodyScale)
    {
        RectangleF at = LabelRect(in bounds, state);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, label, in at, at.Width - UiMetrics.Space2, TextColor(state), UiPalette.TextOutline, scale);
    }

    /// <summary>Draws the button in a window's skin pass, at <paramref name="opacity"/> while its window comes or goes.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, UiButtonState state, float opacity = 1f) =>
        DrawFace(spriteBatch, skin, in bounds, Fill(kind, state).WithAlphaFactor(opacity), state == UiButtonState.Pressed ? 1f : 0f, state == UiButtonState.Disabled ? 0f : opacity);

    /// <summary>
    /// Draws a button face in any <paramref name="fill"/>: a lit top edge and a bottom lip that both go as the face is
    /// pressed down (<paramref name="press"/> 0 to 1). <paramref name="relief"/> is 0 for a flat button.
    /// </summary>
    internal static void DrawFace(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, ColorRgba fill, float press, float relief)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float drop = MathF.Round(PressShift * press);
        RectangleF face = new(bounds.X, bounds.Y + drop, bounds.Width, bounds.Height - drop);
        skin.DrawFill(spriteBatch, in face, fill);
        float lit = relief * (1f - press);
        if (lit > 0f)
        {
            skin.DrawEdge(spriteBatch, in face, UiSide.Top, LightHeight, UiPalette.ButtonLight.WithAlphaFactor(lit));
            skin.DrawEdge(spriteBatch, in face, UiSide.Bottom, LipHeight, UiPalette.ButtonLip.WithAlphaFactor(lit));
        }
    }

    /// <summary>Draws the button in a dialog's geometry pass.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF bounds, UiButtonKind kind, UiButtonState state)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float drop = state == UiButtonState.Pressed ? PressShift : 0f;
        RectangleF face = new(bounds.X, bounds.Y + drop, bounds.Width, bounds.Height - drop);
        batch.FillRectangle(in face, Fill(kind, state));
        if (state is UiButtonState.Normal or UiButtonState.Hover)
        {
            batch.FillRectangle(new RectangleF(face.X, face.Y, face.Width, LightHeight), UiPalette.ButtonLight);
            batch.FillRectangle(new RectangleF(face.X, face.Bottom - LipHeight, face.Width, LipHeight), UiPalette.ButtonLip);
        }
    }
}
