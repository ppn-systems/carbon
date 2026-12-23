// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The button of in-world windows and dialogs (docs/art/hud-ui.md). The rectangle drawn is the rectangle the window
/// hit-tests.
/// </summary>
public static class UiButton
{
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

    /// <summary>Gets where the label of a button goes: one unit lower while held, so the state is not told by fill alone.</summary>
    public static RectangleF LabelRect(in RectangleF bounds, UiButtonState state) =>
        state == UiButtonState.Pressed ? new RectangleF(bounds.X, bounds.Y + 1f, bounds.Width, bounds.Height) : bounds;

    /// <summary>Draws the label centred on the button and cut to its width, in a window's text pass.</summary>
    public static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> label, in RectangleF bounds, UiButtonState state, float scale = UiMetrics.BodyScale)
    {
        RectangleF at = LabelRect(in bounds, state);
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, label, in at, at.Width - UiMetrics.Space2, TextColor(state), UiPalette.TextOutline, scale);
    }

    /// <summary>Draws the button in a window's skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, UiButtonState state)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, Fill(kind, state));
    }

    /// <summary>Draws the button in a dialog's geometry pass.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF bounds, UiButtonKind kind, UiButtonState state)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(in bounds, Fill(kind, state));
    }
}
