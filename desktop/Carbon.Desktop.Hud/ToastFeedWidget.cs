// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Right-aligned notices on the HUD plate, all one width. A <see cref="NoticeTone"/> picks the left bar and the glyph; a
/// repeat of a toast still on screen bumps its count (<c>×3</c>), restarts its time and pulses it once. A new toast slides
/// in from the right, a leaving one fades, and the others close the gap; with <see cref="ReduceMotion"/> they only fade.
/// This draws them: <see cref="ToastQueue"/> decides which show, <see cref="ToastLayout"/> where.
/// </summary>
internal sealed class ToastFeedWidget
{
    /// <summary>The most toasts on screen; the oldest goes first, warnings and errors last.</summary>
    public const int MaxToasts = 5;

    /// <summary>Length of a new toast's slide in, and of the others closing a gap.</summary>
    internal const float EnterSeconds = 0.16f;

    /// <summary>Length of the fade out at the end of a toast's time.</summary>
    internal const float LeaveSeconds = 0.15f;

    internal const float SlideInPixels = 24f;
    internal const float PulseScale = 0.06f;
    internal const float MinWidth = 260f;
    internal const float MaxWidth = 460f;

    /// <summary>Height of a toast of one line; each further line adds the font's.</summary>
    internal const float BoxHeight = 26f;

    internal const float BoxGap = 4f;

    private const float GlyphSize = 12f;
    private const float GlyphX = HudPlate.EdgeWidth + 8f;
    private const float TextTop = 4f;

    /// <summary>Where the text starts in a toast's plate.</summary>
    internal const float TextX = GlyphX + GlyphSize + 8f;

    /// <summary>Room kept right of the text.</summary>
    internal const float TextRight = 10f;

    private readonly ToastQueue _queue = new();
    private readonly ToastLayout _layout = new();

    /// <summary>Gets or sets the ReduceMotion setting: toasts fade in place.</summary>
    internal bool ReduceMotion { get; set; }

    /// <summary>Gets the number of toasts on screen.</summary>
    internal int Count => _queue.Toasts.Count;

    /// <summary>Gets the line toast <paramref name="index"/> shows, with its repeat count.</summary>
    internal string DisplayText(int index) => _queue.Toasts[index].Display;

    /// <summary>Gets the lines of toast <paramref name="index"/> as arranged; the second is empty for one line.</summary>
    internal (string First, string Second) Lines(int index) =>
        (_queue.Toasts[index].Place.Lines.First, _queue.Toasts[index].Place.Lines.Second);

    /// <summary>Gets the seconds toast <paramref name="index"/> has left.</summary>
    internal float RemainingSeconds(int index) => _queue.Toasts[index].RemainingSeconds;

    /// <summary>Gets how long a toast with <paramref name="message"/> stays: longer lines and warnings stay longer.</summary>
    internal static float LifetimeFor(string message, NoticeTone tone) => ToastQueue.LifetimeFor(message, tone);

    /// <summary>Gets the colour of the left bar and glyph of a toast of <paramref name="tone"/>.</summary>
    internal static ColorRgba EdgeFor(NoticeTone tone) => tone switch
    {
        NoticeTone.Success => HudCardColors.Good,
        NoticeTone.Warning => UiPalette.BorderActive,
        NoticeTone.Error => HudCardColors.Bad,
        NoticeTone.Info => UiPalette.TextMuted,
        _ => UiPalette.TextMuted,
    };

    /// <summary>Gets the text colour of a toast of <paramref name="tone"/>.</summary>
    internal static ColorRgba TextFor(NoticeTone tone) => tone switch
    {
        NoticeTone.Success => UiPalette.SuccessText,
        NoticeTone.Warning => UiPalette.TextWarm,
        NoticeTone.Error => UiPalette.DangerText,
        NoticeTone.Info => UiPalette.TextPrimary,
        _ => UiPalette.TextPrimary,
    };

    public void Push(string message, NoticeTone tone = NoticeTone.Info) => _queue.Push(message, tone);

    public void Step(float frameDt) => _queue.Step(frameDt);

    /// <summary>Lays the toasts out in <paramref name="font"/>; drawing does this, and costs nothing when nothing changed.</summary>
    internal void Arrange(BitmapFont font) => _layout.Arrange(_queue.Toasts, _queue.Revision, font);

    /// <summary>Gets how far right of its place toast <paramref name="index"/> still is, in whole pixels.</summary>
    internal float SlideX(int index) => this.ReduceMotion
        ? 0f
        : MathF.Round(SlideInPixels * (1f - UiMotion.EaseOutBack(_queue.Toasts[index].Age / EnterSeconds)));

    /// <summary>Gets how far under the first place toast <paramref name="index"/> shows; between places while a gap closes.</summary>
    internal float ShownTop(int index)
    {
        ToastPlace place = _queue.Toasts[index].Place;
        return this.ReduceMotion ? place.Top : place.ShownTop;
    }

    /// <summary>Gets how much larger than its size a repeated toast's plate is now; 1 at rest.</summary>
    internal float Pulse(int index)
    {
        float t = _queue.Toasts[index].PulseAge / EnterSeconds;
        return this.ReduceMotion || t >= 1f ? 1f : 1f + (PulseScale * MathF.Sin(MathF.PI * t));
    }

    /// <summary>Gets how opaque toast <paramref name="index"/> is: it fades in as it arrives and out at the end.</summary>
    internal float Opacity(int index)
    {
        Toast toast = _queue.Toasts[index];
        float arrived = Math.Clamp(toast.Age / (EnterSeconds * 0.6f), 0f, 1f);
        return toast.RemainingSeconds >= LeaveSeconds ? arrived : arrived * (1f - UiMotion.EaseInCubic(1f - (toast.RemainingSeconds / LeaveSeconds)));
    }

    /// <summary>Gets the plate of toast <paramref name="index"/>, as arranged, in a stack that ends at <paramref name="rightEdge"/>.</summary>
    internal RectangleF Box(int index, float rightEdge, float topY) =>
        new(
            rightEdge + this.SlideX(index) - _layout.Width,
            topY + MathF.Round(this.ShownTop(index)),
            _layout.Width,
            _queue.Toasts[index].Place.Height);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, float rightEdge, float topY)
    {
        this.Arrange(font);
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF box = this.Box(i, rightEdge, topY);
            float grow = this.Pulse(i) - 1f;
            if (grow > 0f)
            {
                float x = MathF.Round(box.Width * grow * 0.5f);
                float y = MathF.Round(BoxHeight * grow * 0.5f);
                box = new RectangleF(box.X - x, box.Y - y, box.Width + (x * 2f), box.Height + (y * 2f));
            }

            HudPlate.Draw(spriteBatch, skin, in box, edge: EdgeFor(_queue.Toasts[i].Tone), opacity: this.Opacity(i));
        }
    }

    /// <summary>Draws each toast's glyph beside its first line: a tick, a triangle, a cross or a dot.</summary>
    public void DrawGeometry(GeometryBatch batch, BitmapFont font, float rightEdge, float topY)
    {
        ArgumentNullException.ThrowIfNull(batch);
        this.Arrange(font);
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF box = this.Box(i, rightEdge, topY);
            NoticeTone tone = _queue.Toasts[i].Tone;
            ColorRgba color = EdgeFor(tone).WithAlphaFactor(this.Opacity(i));
            float x = box.X + GlyphX;
            float y = box.Y + ((BoxHeight - GlyphSize) * 0.5f);
            switch (tone)
            {
                case NoticeTone.Success:
                    batch.DrawLine(new Vector2(x + 1f, y + 6f), new Vector2(x + 4.5f, y + 9.5f), color, 2f);
                    batch.DrawLine(new Vector2(x + 4f, y + 9.5f), new Vector2(x + 11f, y + 2.5f), color, 2f);
                    break;
                case NoticeTone.Warning:
                    batch.FillTriangle(new Vector2(x + 6f, y + 1f), new Vector2(x + 12f, y + 11f), new Vector2(x, y + 11f), color);
                    break;
                case NoticeTone.Error:
                    batch.DrawLine(new Vector2(x + 2f, y + 2f), new Vector2(x + 10f, y + 10f), color, 2f);
                    batch.DrawLine(new Vector2(x + 10f, y + 2f), new Vector2(x + 2f, y + 10f), color, 2f);
                    break;
                case NoticeTone.Info:
                default:
                    batch.FillCircle(new Vector2(x + 6f, y + 6f), 3f, color, 12);
                    break;
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, float rightEdge, float topY)
    {
        this.Arrange(font);
        for (int i = 0; i < this.Count; i++)
        {
            Toast toast = _queue.Toasts[i];
            float opacity = this.Opacity(i);
            RectangleF box = this.Box(i, rightEdge, topY);
            ColorRgba color = TextFor(toast.Tone).WithAlphaFactor(opacity);
            ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
            float width = box.Width - TextX - TextRight;
            Vector2 at = new(box.X + TextX, box.Y + TextTop);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, toast.Place.Lines.First, at, width, color, outline, 1f);
            if (toast.Place.Lines.Lines > 1)
            {
                at.Y += _layout.LinePitch;
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, toast.Place.Lines.Second, at, width, color, outline, 1f);
            }
        }
    }
}
