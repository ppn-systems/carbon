// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Fading right-aligned notices. Each toast has a <see cref="NoticeTone"/> that picks its colours; a repeat of a toast
/// still on screen bumps its count (<c>×3</c>) and restarts its time instead of stacking a copy. Longer lines and
/// warnings stay longer.
/// </summary>
internal sealed class ToastFeedWidget
{
    /// <summary>The most toasts on screen; the oldest goes first, warnings and errors last.</summary>
    public const int MaxToasts = 5;

    private const float BoxHeight = 25f;
    private const float RowPitch = 29f;

    private const float BaseSeconds = 2.8f;
    private const float SecondsPerChar = 0.03f;
    private const float MaxLengthBonus = 2.2f;
    private const float AttentionBonus = 1f;
    private const float FadeSeconds = 0.8f;

    private readonly List<NotificationToast> _toasts = new(MaxToasts + 1);
    private readonly float[] _cachedBoxWidths = new float[MaxToasts];
    private readonly string?[] _cachedDisplays = new string?[MaxToasts];
    private BitmapFont? _cachedFont;

    /// <summary>Gets the number of toasts on screen.</summary>
    internal int Count => _toasts.Count;

    /// <summary>Gets the line toast <paramref name="index"/> shows, with its repeat count.</summary>
    internal string DisplayText(int index) => _toasts[index].Display;

    /// <summary>Gets the seconds toast <paramref name="index"/> has left.</summary>
    internal float RemainingSeconds(int index) => _toasts[index].RemainingSeconds;

    /// <summary>Gets how long a toast with <paramref name="message"/> stays: longer lines and warnings stay longer.</summary>
    internal static float LifetimeFor(string message, NoticeTone tone) =>
        BaseSeconds + MathF.Min(message.Length * SecondsPerChar, MaxLengthBonus) + (tone is NoticeTone.Warning or NoticeTone.Error ? AttentionBonus : 0f);

    /// <summary>Gets the border colour of a toast of <paramref name="tone"/>.</summary>
    internal static ColorRgba BorderFor(NoticeTone tone) => tone switch
    {
        NoticeTone.Success => UiPalette.ConfirmBorder,
        NoticeTone.Warning => UiPalette.BorderActive,
        NoticeTone.Error => UiPalette.DangerBorder,
        NoticeTone.Info => UiPalette.BorderOuter,
        _ => UiPalette.BorderOuter,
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
                _toasts.RemoveAt(i);
                _toasts.Add(toast with
                {
                    Repeats = repeats,
                    Display = string.Create(CultureInfo.InvariantCulture, $"{text} ×{repeats}"),
                    RemainingSeconds = life,
                });
                return;
            }
        }

        _toasts.Add(new NotificationToast(text, text, tone, 1, life));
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
            float rem = _toasts[i].RemainingSeconds - frameDt;
            if (rem <= 0f)
            {
                _toasts.RemoveAt(i);
            }
            else
            {
                _toasts[i] = _toasts[i] with { RemainingSeconds = rem };
            }
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, float rightEdge, float topY)
    {
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            byte alpha = (byte)(Math.Clamp(toast.RemainingSeconds / FadeSeconds, 0f, 1f) * 235f);
            RectangleF box = this.Box(font, toast.Display, rightEdge, topY, i);
            skin.DrawInset(spriteBatch, box, WithAlpha(UiPalette.WindowFill, alpha), WithAlpha(BorderFor(toast.Tone), alpha));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont boxFont, BitmapFont font, float rightEdge, float topY)
    {
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            byte alpha = (byte)(Math.Clamp(toast.RemainingSeconds / FadeSeconds, 0f, 1f) * 255f);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                toast.Display,
                this.Box(boxFont, toast.Display, rightEdge, topY, i),
                WithAlpha(TextFor(toast.Tone), alpha),
                WithAlpha(UiPalette.TextOutline, alpha),
                1f);
        }
    }

    private RectangleF Box(BitmapFont font, string text, float rightEdge, float topY, int index)
    {
        if (!ReferenceEquals(_cachedFont, font))
        {
            _cachedFont = font;
            Array.Clear(_cachedDisplays);
        }

        float w;
        if (string.Equals(_cachedDisplays[index], text, StringComparison.Ordinal))
        {
            w = _cachedBoxWidths[index];
        }
        else
        {
            w = font.MeasureString(text, TextLayoutOptions.Default, 1f).Width + 24f;
            _cachedDisplays[index] = text;
            _cachedBoxWidths[index] = w;
        }

        return BoxRect(w, rightEdge, topY, index);
    }

    private static ColorRgba WithAlpha(ColorRgba color, byte alpha) => new(color.R, color.G, color.B, alpha);

    private readonly record struct NotificationToast(string Message, string Display, NoticeTone Tone, int Repeats, float RemainingSeconds);
}
