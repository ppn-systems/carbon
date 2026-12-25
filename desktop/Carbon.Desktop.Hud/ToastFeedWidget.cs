// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Right-aligned notices on the HUD plate, all one width. A <see cref="NoticeTone"/> picks the left bar and the glyph; a
/// repeat of a toast still on screen bumps its count (<c>×3</c>), restarts its time and pulses it once instead of stacking
/// a copy. Longer lines and warnings stay longer. A new toast slides in from the right, a leaving one fades, and the
/// others close the gap; with <see cref="ReduceMotion"/> they only fade.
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

    private const float BoxHeight = 26f;
    private const float RowPitch = 30f;
    private const float GlyphSize = 12f;
    private const float GlyphX = HudPlate.EdgeWidth + 8f;
    private const float TextX = GlyphX + GlyphSize + 8f;
    private const float TextRight = 10f;

    private const float BaseSeconds = 2.8f;
    private const float SecondsPerChar = 0.03f;
    private const float MaxLengthBonus = 2.2f;
    private const float AttentionBonus = 1f;

    private readonly List<NotificationToast> _toasts = new(MaxToasts + 1);
    private readonly float[] _cachedBoxWidths = new float[MaxToasts];
    private readonly string?[] _cachedDisplays = new string?[MaxToasts];
    private BitmapFont? _cachedFont;

    /// <summary>Gets or sets the ReduceMotion setting: toasts fade in place.</summary>
    internal bool ReduceMotion { get; set; }

    /// <summary>Gets the number of toasts on screen.</summary>
    internal int Count => _toasts.Count;

    /// <summary>Gets the line toast <paramref name="index"/> shows, with its repeat count.</summary>
    internal string DisplayText(int index) => _toasts[index].Display;

    /// <summary>Gets the seconds toast <paramref name="index"/> has left.</summary>
    internal float RemainingSeconds(int index) => _toasts[index].RemainingSeconds;

    /// <summary>Gets how long a toast with <paramref name="message"/> stays: longer lines and warnings stay longer.</summary>
    internal static float LifetimeFor(string message, NoticeTone tone) =>
        BaseSeconds + MathF.Min(message.Length * SecondsPerChar, MaxLengthBonus) + (tone is NoticeTone.Warning or NoticeTone.Error ? AttentionBonus : 0f);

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

    public void Push(string message, NoticeTone tone = NoticeTone.Info)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        string text = message.Trim();
        float life = LifetimeFor(text, tone);
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            if (toast.Tone == tone && string.Equals(toast.Message, text, StringComparison.Ordinal))
            {
                int repeats = toast.Repeats + 1;
                float shown = toast.ShownRow;
                _toasts.RemoveAt(i);
                _toasts.Add(toast with
                {
                    FromRow = shown,
                    SlideAge = 0f,
                    Row = _toasts.Count,
                    PulseAge = 0f,
                    Repeats = repeats,
                    Display = string.Create(CultureInfo.InvariantCulture, $"{text} ×{repeats}"),
                    RemainingSeconds = life,
                });
                return;
            }
        }

        _toasts.Add(new NotificationToast(text, text, tone, 1, life)
        {
            Row = _toasts.Count,
            FromRow = _toasts.Count,
            SlideAge = EnterSeconds,
            PulseAge = EnterSeconds,
        });
        if (_toasts.Count > MaxToasts)
        {
            this.DropOne();
        }
    }

    // A warning or error keeps its full time: the oldest other toast makes room, even when it is the new one.
    private void DropOne()
    {
        for (int i = 0; i < _toasts.Count; i++)
        {
            if (_toasts[i].Tone is not (NoticeTone.Warning or NoticeTone.Error))
            {
                _toasts.RemoveAt(i);
                return;
            }
        }

        _toasts.RemoveAt(0);
    }

    /// <summary>Gets the box of toast <paramref name="index"/>, ending at <paramref name="rightEdge"/>.</summary>
    internal static RectangleF BoxRect(float width, float rightEdge, float topY, int index) =>
        new(rightEdge - width, topY + (index * RowPitch), width, BoxHeight);

    public void Step(float frameDt)
    {
        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            NotificationToast toast = _toasts[i];
            float rem = toast.RemainingSeconds - frameDt;
            if (rem <= 0f)
            {
                _toasts.RemoveAt(i);
            }
            else
            {
                _toasts[i] = toast with
                {
                    RemainingSeconds = rem,
                    Age = toast.Age + frameDt,
                    SlideAge = toast.SlideAge + frameDt,
                    PulseAge = toast.PulseAge + frameDt,
                };
            }
        }

        // A toast whose place changed starts moving from where it shows now.
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            if (toast.Row != i)
            {
                _toasts[i] = toast with { FromRow = toast.ShownRow, Row = i, SlideAge = 0f };
            }
        }
    }

    /// <summary>Gets how far right of its place toast <paramref name="index"/> still is, in whole pixels.</summary>
    internal float SlideX(int index) => this.ReduceMotion
        ? 0f
        : MathF.Round(SlideInPixels * (1f - UiMotion.EaseOutBack(_toasts[index].Age / EnterSeconds)));

    /// <summary>Gets the row, counted from the top, toast <paramref name="index"/> shows at; between rows while a gap closes.</summary>
    internal float ShownRow(int index) => this.ReduceMotion ? index : _toasts[index].ShownRow;

    /// <summary>Gets how much larger than its size a repeated toast's plate is now; 1 at rest.</summary>
    internal float Pulse(int index)
    {
        float t = _toasts[index].PulseAge / EnterSeconds;
        return this.ReduceMotion || t >= 1f ? 1f : 1f + (PulseScale * MathF.Sin(MathF.PI * t));
    }

    /// <summary>Gets how opaque toast <paramref name="index"/> is: it fades in as it arrives and out at the end.</summary>
    internal float Opacity(int index)
    {
        NotificationToast toast = _toasts[index];
        float arrived = Math.Clamp(toast.Age / (EnterSeconds * 0.6f), 0f, 1f);
        return toast.RemainingSeconds >= LeaveSeconds ? arrived : arrived * (1f - UiMotion.EaseInCubic(1f - (toast.RemainingSeconds / LeaveSeconds)));
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, float rightEdge, float topY)
    {
        float width = this.Width(font);
        for (int i = 0; i < _toasts.Count; i++)
        {
            RectangleF box = this.Box(width, rightEdge, topY, i);
            float grow = this.Pulse(i) - 1f;
            if (grow > 0f)
            {
                float x = MathF.Round(box.Width * grow * 0.5f);
                float y = MathF.Round(box.Height * grow * 0.5f);
                box = new RectangleF(box.X - x, box.Y - y, box.Width + (x * 2f), box.Height + (y * 2f));
            }

            HudPlate.Draw(spriteBatch, skin, in box, edge: EdgeFor(_toasts[i].Tone), opacity: this.Opacity(i));
        }
    }

    /// <summary>Draws each toast's glyph: a tick, a triangle, a cross or a dot.</summary>
    public void DrawGeometry(GeometryBatch batch, BitmapFont font, float rightEdge, float topY)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float width = this.Width(font);
        for (int i = 0; i < _toasts.Count; i++)
        {
            RectangleF box = this.Box(width, rightEdge, topY, i);
            NoticeTone tone = _toasts[i].Tone;
            ColorRgba color = EdgeFor(tone).WithAlphaFactor(this.Opacity(i));
            float x = box.X + GlyphX;
            float y = box.Y + ((box.Height - GlyphSize) * 0.5f);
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

    public void DrawText(SpriteBatch spriteBatch, BitmapFont boxFont, BitmapFont font, float rightEdge, float topY)
    {
        float width = this.Width(boxFont);
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            float opacity = this.Opacity(i);
            RectangleF box = this.Box(width, rightEdge, topY, i);
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                toast.Display,
                new Vector2(box.X + TextX, box.Y + 4f),
                box.Width - TextX - TextRight,
                TextFor(toast.Tone).WithAlphaFactor(opacity),
                UiPalette.TextOutline.WithAlphaFactor(opacity),
                1f);
        }
    }

    private RectangleF Box(float width, float rightEdge, float topY, int index) =>
        BoxRect(width, rightEdge + this.SlideX(index), topY + MathF.Round(this.ShownRow(index) * RowPitch), 0);

    // One width for the whole stack: the widest line, within the limits.
    private float Width(BitmapFont font)
    {
        if (!ReferenceEquals(_cachedFont, font))
        {
            _cachedFont = font;
            Array.Clear(_cachedDisplays);
        }

        float widest = MinWidth;
        for (int i = 0; i < _toasts.Count; i++)
        {
            string text = _toasts[i].Display;
            if (!string.Equals(_cachedDisplays[i], text, StringComparison.Ordinal))
            {
                _cachedDisplays[i] = text;
                _cachedBoxWidths[i] = MathF.Ceiling(font.MeasureString(text, TextLayoutOptions.Default, 1f).Width) + TextX + TextRight;
            }

            widest = MathF.Max(widest, _cachedBoxWidths[i]);
        }

        return MathF.Min(widest, MaxWidth);
    }

    private readonly record struct NotificationToast(string Message, string Display, NoticeTone Tone, int Repeats, float RemainingSeconds)
    {
        public float Age { get; init; }

        public int Row { get; init; }

        public float FromRow { get; init; }

        public float SlideAge { get; init; }

        public float PulseAge { get; init; }

        public float ShownRow => this.FromRow + ((this.Row - this.FromRow) * UiMotion.EaseOutCubic(this.SlideAge / EnterSeconds));
    }
}
