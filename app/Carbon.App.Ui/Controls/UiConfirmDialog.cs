// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Ui.Controls;

/// <summary>
/// The one question of a window: the window behind is dimmed, the panel rises and fades in, and it fades out when closed
/// with what it last asked. With reduced motion it only fades.
/// </summary>
internal sealed class UiConfirmDialog
{
    public const float EnterSeconds = 0.16f;
    public const float LeaveSeconds = 0.11f;
    public const float Rise = 8f;

    private static readonly ColorRgba s_dim = new(4, 6, 12, 120);

    private UiDialogContent _content;
    private bool _open;
    private float _changed;
    private float _progress;

    /// <summary>Gets whether anything of the dialog is on screen.</summary>
    public bool IsVisible => _open || _progress > 0f;

    /// <summary>Gets the alpha of this frame.</summary>
    public float Alpha { get; private set; }

    /// <summary>Gets how far below its place the panel is this frame.</summary>
    public float Offset { get; private set; }

    /// <summary>Gets what is asked, kept while the dialog leaves.</summary>
    public UiDialogContent Content => _content;

    /// <summary>Advances the dialog; give <paramref name="content"/> while it is open.</summary>
    public void Update(bool open, in UiDialogContent content, float time, bool reduceMotion)
    {
        if (open)
        {
            _content = content;
        }

        if (open != _open)
        {
            _open = open;

            // Continue from where the other animation was.
            _changed = time - ((open ? _progress : 1f - _progress) * (open ? EnterSeconds : LeaveSeconds));
        }

        float t = Math.Clamp((time - _changed) / (_open ? EnterSeconds : LeaveSeconds), 0f, 1f);
        _progress = _open ? t : MathF.Min(_progress, 1f - t);
        this.Alpha = _open ? _progress : 1f - UiMotion.EaseInCubic(1f - _progress);
        this.Offset = reduceMotion ? 0f
            : _open ? MathF.Round(Rise * (1f - UiMotion.EaseOutBack(_progress)))
            : MathF.Round(Rise * UiMotion.EaseInCubic(1f - _progress));
    }

    /// <summary>Gets where the dialog is drawn this frame.</summary>
    public UiDialogLayout Layout(int viewportWidth, int viewportHeight) =>
        UiDialogLayout.For(viewportWidth, viewportHeight, _content.HasCell, _content.HasStepper, _content.HasMax).Lowered(this.Offset);

    /// <summary>Draws the dim, the panel and the buttons in a skin pass.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight, Vector2? mouse, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float a = this.Alpha;
        UiDialogLayout layout = this.Layout(viewportWidth, viewportHeight);
        skin.DrawFill(spriteBatch, new RectangleF(0f, 0f, viewportWidth, viewportHeight), s_dim.WithAlphaFactor(a));
        RectangleF box = layout.Box;
        skin.DrawFill(spriteBatch, new RectangleF(box.X + 4f, box.Bottom, box.Width - 8f, 4f), UiPalette.Scrim.WithAlphaFactor(a));
        skin.DrawFill(spriteBatch, in box, skin.Mood.Glass(UiPalette.GlassWindow).WithAlphaFactor(a));
        MoodLines.Hairline(spriteBatch, skin, in box, UiPalette.Hairline.WithAlphaFactor(a));
        MoodLines.Ember(spriteBatch, skin, in box, 2f, UiPalette.EmberLight.WithAlphaFactor(a));
        DrawButton(spriteBatch, skin, layout.Confirm, _content.ConfirmKind, mouse, pointerDown, a, !_content.ConfirmDisabled);
        DrawButton(spriteBatch, skin, layout.Cancel, UiButtonKind.Secondary, mouse, pointerDown, a, enabled: true);
    }

    /// <summary>Draws the texts in a text pass.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, int viewportHeight, Vector2? mouse, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(font);
        float a = this.Alpha;
        UiDialogLayout layout = this.Layout(viewportWidth, viewportHeight);
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(a);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, _content.Title, layout.TitleAt, layout.Box.Width - 32f, UiPalette.TextPrimary.WithAlphaFactor(a), outline, UiMetrics.TitleScale);

        RectangleF body = layout.Body;
        float y = body.Y;
        if (_content.Subject.Length > 0)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, _content.Subject, new Vector2(body.X, y), body.Width, _content.SubjectColor.WithAlphaFactor(a), outline, UiMetrics.BodyScale);
            y += MathF.Round(font.LineHeight * UiMetrics.BodyScale) + 2f;
        }

        TextLayoutOptions wrap = new(body.Width, wordWrap: true);
        spriteBatch.DrawOutlinedString(font, _content.Body, new Vector2(body.X, y), in wrap, UiPalette.TextPrimary.WithAlphaFactor(a), outline, UiMetrics.BodyScale);
        DrawLabel(spriteBatch, font, _content.ConfirmLabel, layout.Confirm, mouse, pointerDown, a, !_content.ConfirmDisabled);
        DrawLabel(spriteBatch, font, _content.CancelLabel, layout.Cancel, mouse, pointerDown, a, enabled: true);
    }

    private static void DrawButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, UiButtonKind kind, Vector2? mouse, bool pointerDown, float alpha, bool enabled)
    {
        UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown, enabled);
        UiButton.DrawFace(spriteBatch, skin, in rect, UiButton.Fill(kind, state).WithAlphaFactor(alpha), state == UiButtonState.Pressed ? 1f : 0f, alpha);
    }

    private static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, string label, RectangleF rect, Vector2? mouse, bool pointerDown, float alpha, bool enabled)
    {
        UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown, enabled);
        RectangleF at = UiButton.LabelRect(in rect, state);
        UiText.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            label,
            in at,
            at.Width - UiMetrics.Space2,
            UiButton.TextColor(state).WithAlphaFactor(alpha),
            UiPalette.TextOutline.WithAlphaFactor(alpha),
            UiMetrics.BodyScale);
    }
}
